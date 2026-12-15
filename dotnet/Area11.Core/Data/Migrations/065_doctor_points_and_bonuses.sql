-- Doctor rewards are a separate ledger from buyer loyalty (migration 064). A marked product
-- earns only on its own net line value; the bill's Doctor is the beneficiary, never the buyer.

ALTER TABLE products ADD COLUMN is_prescription INTEGER NOT NULL DEFAULT 0
  CHECK (is_prescription IN (0, 1));

-- Frozen sale snapshots: old bills remain unqualified. These columns are written with the sale
-- transaction so a later product-master edit cannot change the value/eligibility of a past bill.
ALTER TABLE sale_items ADD COLUMN is_prescription_at_sale INTEGER NOT NULL DEFAULT 0
  CHECK (is_prescription_at_sale IN (0, 1));
ALTER TABLE sale_items ADD COLUMN tax_paisa_at_sale INTEGER NOT NULL DEFAULT 0
  CHECK (tax_paisa_at_sale >= 0);
ALTER TABLE sale_items ADD COLUMN net_rx_value_paisa INTEGER NOT NULL DEFAULT 0
  CHECK (net_rx_value_paisa >= 0);
ALTER TABLE sale_items ADD COLUMN doctor_points_centi INTEGER NOT NULL DEFAULT 0
  CHECK (doctor_points_centi >= 0);

-- Held carts are not sales, but must keep the Doctor attribution when resumed. Drafts already
-- serialize SaleInput and need no parallel schema.
ALTER TABLE held_carts ADD COLUMN doctor_id INTEGER REFERENCES customers(id);

-- A milestone is created at each 500-point threshold. Approval is review only: pending and
-- approved rows neither reserve nor debit points. Only actual payout writes the negative ledger
-- entry, and payout rechecks the live balance after any returns.
CREATE TABLE doctor_bonuses (
  id                INTEGER PRIMARY KEY AUTOINCREMENT,
  doctor_id         INTEGER NOT NULL REFERENCES customers(id),
  points_centi      INTEGER NOT NULL DEFAULT 50000 CHECK (points_centi = 50000),
  amount_paisa      INTEGER NOT NULL DEFAULT 50000 CHECK (amount_paisa = 50000),
  status            TEXT NOT NULL DEFAULT 'pending' CHECK (status IN ('pending', 'approved', 'paid')),
  created_at        TEXT NOT NULL,
  created_by_id     INTEGER REFERENCES users(id),
  created_by_name   TEXT NOT NULL,
  approved_at       TEXT,
  approved_by_id    INTEGER REFERENCES users(id),
  approved_by_name  TEXT,
  paid_at           TEXT,
  paid_by_id        INTEGER REFERENCES users(id),
  paid_by_name      TEXT,
  CHECK (
    (status = 'pending' AND approved_at IS NULL AND paid_at IS NULL)
    OR (status = 'approved' AND approved_at IS NOT NULL AND paid_at IS NULL)
    OR (status = 'paid' AND approved_at IS NOT NULL AND paid_at IS NOT NULL)
  )
);
CREATE INDEX idx_doctor_bonuses_doctor_status ON doctor_bonuses(doctor_id, status, id);

CREATE TABLE doctor_bonus_events (
  id             INTEGER PRIMARY KEY AUTOINCREMENT,
  bonus_id       INTEGER NOT NULL REFERENCES doctor_bonuses(id),
  event_type     TEXT NOT NULL CHECK (event_type IN ('created', 'approved', 'paid')),
  old_status     TEXT,
  new_status     TEXT NOT NULL CHECK (new_status IN ('pending', 'approved', 'paid')),
  user_id        INTEGER REFERENCES users(id),
  user_name      TEXT NOT NULL,
  created_at     TEXT NOT NULL,
  note           TEXT
);
CREATE INDEX idx_doctor_bonus_events_bonus ON doctor_bonus_events(bonus_id, id);

-- The expense and online-wallet rows are committed atomically with this payout and ledger debit.
CREATE TABLE doctor_bonus_payments (
  id                INTEGER PRIMARY KEY AUTOINCREMENT,
  bonus_id          INTEGER NOT NULL UNIQUE REFERENCES doctor_bonuses(id),
  doctor_id         INTEGER NOT NULL REFERENCES customers(id),
  method            TEXT NOT NULL CHECK (method IN ('cash', 'online')),
  amount_paisa      INTEGER NOT NULL DEFAULT 50000 CHECK (amount_paisa = 50000),
  points_centi      INTEGER NOT NULL DEFAULT 50000 CHECK (points_centi = 50000),
  tag               TEXT,
  shift_id          INTEGER REFERENCES shifts(id),
  expense_id        INTEGER NOT NULL UNIQUE REFERENCES expenses(id),
  online_entry_id   INTEGER UNIQUE REFERENCES online_entries(id),
  paid_by_id        INTEGER NOT NULL REFERENCES users(id),
  paid_by_name      TEXT NOT NULL,
  created_at        TEXT NOT NULL,
  CHECK (
    (method = 'cash' AND tag IS NULL AND online_entry_id IS NULL)
    OR (method = 'online' AND length(trim(IFNULL(tag, ''))) > 0 AND online_entry_id IS NOT NULL)
  )
);
CREATE INDEX idx_doctor_bonus_payments_shift ON doctor_bonus_payments(shift_id, created_at);

-- One immutable ledger row per original Rx sale line and each linked return/void/payout.
-- Points are integer hundredths: 1 point = 100 centi-points; Rs 100 = 1 point.
CREATE TABLE doctor_points_ledger (
  id                         INTEGER PRIMARY KEY AUTOINCREMENT,
  doctor_id                  INTEGER NOT NULL REFERENCES customers(id),
  event_type                 TEXT NOT NULL CHECK (event_type IN ('sale', 'return', 'provisional_return', 'void', 'bonus_payout')),
  sale_id                    INTEGER REFERENCES sales(id),
  sale_item_id               INTEGER REFERENCES sale_items(id),
  sale_return_id             INTEGER REFERENCES sale_returns(id),
  provisional_allocation_id  INTEGER REFERENCES provisional_return_allocations(id),
  sale_void_record_id        INTEGER REFERENCES sale_void_records(id),
  doctor_bonus_payment_id    INTEGER REFERENCES doctor_bonus_payments(id),
  qty_base                   REAL NOT NULL DEFAULT 0 CHECK (qty_base >= 0),
  net_rx_value_paisa         INTEGER NOT NULL DEFAULT 0,
  points_centi               INTEGER NOT NULL,
  created_at                 TEXT NOT NULL,
  user_id                    INTEGER REFERENCES users(id),
  user_name                  TEXT NOT NULL,
  note                       TEXT,
  CHECK (
    (event_type = 'sale' AND sale_id IS NOT NULL AND sale_item_id IS NOT NULL
      AND sale_return_id IS NULL AND provisional_allocation_id IS NULL AND sale_void_record_id IS NULL
      AND doctor_bonus_payment_id IS NULL AND qty_base > 0 AND net_rx_value_paisa >= 0 AND points_centi >= 0)
    OR (event_type = 'return' AND sale_id IS NOT NULL AND sale_item_id IS NOT NULL
      AND sale_return_id IS NOT NULL AND provisional_allocation_id IS NULL AND sale_void_record_id IS NULL
      AND doctor_bonus_payment_id IS NULL AND qty_base > 0 AND net_rx_value_paisa <= 0 AND points_centi <= 0)
    OR (event_type = 'provisional_return' AND sale_id IS NOT NULL AND sale_item_id IS NOT NULL
      AND sale_return_id IS NULL AND provisional_allocation_id IS NOT NULL AND sale_void_record_id IS NULL
      AND doctor_bonus_payment_id IS NULL AND qty_base > 0 AND net_rx_value_paisa <= 0 AND points_centi <= 0)
    OR (event_type = 'void' AND sale_id IS NOT NULL AND sale_item_id IS NOT NULL
      AND sale_return_id IS NULL AND provisional_allocation_id IS NULL AND sale_void_record_id IS NOT NULL
      AND doctor_bonus_payment_id IS NULL AND qty_base > 0 AND net_rx_value_paisa <= 0 AND points_centi <= 0)
    OR (event_type = 'bonus_payout' AND sale_id IS NULL AND sale_item_id IS NULL
      AND sale_return_id IS NULL AND provisional_allocation_id IS NULL AND sale_void_record_id IS NULL
      AND doctor_bonus_payment_id IS NOT NULL AND qty_base = 0 AND net_rx_value_paisa = 0 AND points_centi = -50000)
  )
);
CREATE INDEX idx_doctor_points_doctor_date ON doctor_points_ledger(doctor_id, created_at, id);
CREATE INDEX idx_doctor_points_sale_item ON doctor_points_ledger(sale_item_id, event_type);
CREATE UNIQUE INDEX ux_doctor_points_sale_item ON doctor_points_ledger(sale_item_id) WHERE event_type = 'sale';
CREATE UNIQUE INDEX ux_doctor_points_sale_return ON doctor_points_ledger(sale_return_id) WHERE event_type = 'return';
CREATE UNIQUE INDEX ux_doctor_points_pr_allocation ON doctor_points_ledger(provisional_allocation_id) WHERE event_type = 'provisional_return';
CREATE UNIQUE INDEX ux_doctor_points_void_line ON doctor_points_ledger(sale_void_record_id, sale_item_id) WHERE event_type = 'void';
CREATE UNIQUE INDEX ux_doctor_points_bonus_payment ON doctor_points_ledger(doctor_bonus_payment_id) WHERE event_type = 'bonus_payout';

-- A wallet outflow names the Doctor bonus separately from its linked expense.
ALTER TABLE online_entries ADD COLUMN doctor_bonus_id INTEGER REFERENCES doctor_bonuses(id);
CREATE INDEX idx_online_entries_doctor_bonus ON online_entries(doctor_bonus_id);

CREATE TRIGGER doctor_points_ledger_no_update
BEFORE UPDATE ON doctor_points_ledger
BEGIN SELECT RAISE(ABORT, 'Doctor points ledger entries are immutable'); END;
CREATE TRIGGER doctor_points_ledger_no_delete
BEFORE DELETE ON doctor_points_ledger
BEGIN SELECT RAISE(ABORT, 'Doctor points ledger entries are immutable'); END;
CREATE TRIGGER doctor_bonus_events_no_update
BEFORE UPDATE ON doctor_bonus_events
BEGIN SELECT RAISE(ABORT, 'Doctor bonus events are immutable'); END;
CREATE TRIGGER doctor_bonus_events_no_delete
BEFORE DELETE ON doctor_bonus_events
BEGIN SELECT RAISE(ABORT, 'Doctor bonus events are immutable'); END;
CREATE TRIGGER doctor_bonus_payments_no_update
BEFORE UPDATE ON doctor_bonus_payments
BEGIN SELECT RAISE(ABORT, 'Doctor bonus payments are immutable'); END;
CREATE TRIGGER doctor_bonus_payments_no_delete
BEFORE DELETE ON doctor_bonus_payments
BEGIN SELECT RAISE(ABORT, 'Doctor bonus payments are immutable'); END;
CREATE TRIGGER doctor_bonuses_paid_immutable
BEFORE UPDATE ON doctor_bonuses
WHEN OLD.status = 'paid'
BEGIN SELECT RAISE(ABORT, 'A paid Doctor bonus is immutable'); END;
CREATE TRIGGER doctor_bonuses_no_delete
BEFORE DELETE ON doctor_bonuses
BEGIN SELECT RAISE(ABORT, 'Doctor bonus history cannot be deleted'); END;
