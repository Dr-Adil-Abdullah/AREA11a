-- Linked, append-only sale void/dispute decisions. Original sale lines and payment rows stay intact.
-- `sales.status` is the one deliberately mutable projection the owner approved (void / reversed).
CREATE TABLE IF NOT EXISTS sale_void_requests (
  id                  INTEGER PRIMARY KEY AUTOINCREMENT,
  sale_id             INTEGER NOT NULL REFERENCES sales(id),
  operation_id        TEXT NOT NULL UNIQUE,
  approval_mode       TEXT NOT NULL CHECK (approval_mode IN ('same','large','cross','legacy','disputed')),
  source_class        TEXT NOT NULL CHECK (source_class IN ('same_shift','old_shift','legacy','disputed')),
  source_shift_id     INTEGER REFERENCES shifts(id),
  request_shift_id    INTEGER REFERENCES shifts(id),
  amount_paisa        INTEGER NOT NULL CHECK (amount_paisa >= 0),
  reason_code         TEXT NOT NULL,
  reason_text         TEXT NOT NULL CHECK (length(trim(reason_text)) >= 3),
  requested_by_id     INTEGER NOT NULL REFERENCES users(id),
  requested_by_name   TEXT NOT NULL,
  requested_at        TEXT NOT NULL
);
CREATE INDEX IF NOT EXISTS idx_sale_void_requests_sale ON sale_void_requests(sale_id, id);

CREATE TABLE IF NOT EXISTS sale_void_approvals (
  id                  INTEGER PRIMARY KEY AUTOINCREMENT,
  request_id          INTEGER NOT NULL REFERENCES sale_void_requests(id),
  approval_role       TEXT NOT NULL CHECK (approval_role IN ('owner','supervisor')),
  approved_by_id      INTEGER NOT NULL REFERENCES users(id),
  approved_by_name    TEXT NOT NULL,
  approved_at         TEXT NOT NULL,
  UNIQUE(request_id, approval_role)
);

CREATE TABLE IF NOT EXISTS sale_disputes (
  id                  INTEGER PRIMARY KEY AUTOINCREMENT,
  sale_id             INTEGER NOT NULL REFERENCES sales(id),
  reason_code         TEXT NOT NULL,
  reason_text         TEXT NOT NULL CHECK (length(trim(reason_text)) >= 3),
  raised_by_id        INTEGER NOT NULL REFERENCES users(id),
  raised_by_name      TEXT NOT NULL,
  created_at          TEXT NOT NULL
);
CREATE INDEX IF NOT EXISTS idx_sale_disputes_sale ON sale_disputes(sale_id, id);

CREATE TABLE IF NOT EXISTS sale_dispute_notes (
  id                  INTEGER PRIMARY KEY AUTOINCREMENT,
  dispute_id          INTEGER NOT NULL REFERENCES sale_disputes(id),
  note_kind           TEXT NOT NULL CHECK (note_kind IN ('note','evidence')),
  body                TEXT NOT NULL CHECK (length(trim(body)) >= 3),
  user_id             INTEGER NOT NULL REFERENCES users(id),
  user_name           TEXT NOT NULL,
  created_at          TEXT NOT NULL
);
CREATE INDEX IF NOT EXISTS idx_sale_dispute_notes_dispute ON sale_dispute_notes(dispute_id, id);

-- Escalation is a durable action but deliberately does not close a dispute. Exactly one final outcome.
CREATE TABLE IF NOT EXISTS sale_dispute_resolutions (
  id                  INTEGER PRIMARY KEY AUTOINCREMENT,
  dispute_id          INTEGER NOT NULL REFERENCES sale_disputes(id),
  sale_id             INTEGER NOT NULL REFERENCES sales(id),
  outcome             TEXT NOT NULL CHECK (outcome IN ('voided','valid','writeoff','escalated')),
  amount_paisa        INTEGER NOT NULL DEFAULT 0 CHECK (amount_paisa >= 0),
  reason_text         TEXT NOT NULL CHECK (length(trim(reason_text)) >= 3),
  void_record_id      INTEGER REFERENCES sale_void_records(id),
  resolved_by_id      INTEGER NOT NULL REFERENCES users(id),
  resolved_by_name    TEXT NOT NULL,
  created_at          TEXT NOT NULL
);
CREATE UNIQUE INDEX IF NOT EXISTS idx_sale_dispute_one_final_resolution
  ON sale_dispute_resolutions(dispute_id) WHERE outcome <> 'escalated';
CREATE TRIGGER IF NOT EXISTS sale_dispute_resolutions_finalized_no_more
BEFORE INSERT ON sale_dispute_resolutions
WHEN EXISTS (SELECT 1 FROM sale_dispute_resolutions r
             WHERE r.dispute_id = NEW.dispute_id AND r.outcome <> 'escalated')
BEGIN SELECT RAISE(ABORT, 'A resolved sale dispute cannot be changed'); END;
CREATE INDEX IF NOT EXISTS idx_sale_dispute_resolutions_history
  ON sale_dispute_resolutions(dispute_id, id);

CREATE TABLE IF NOT EXISTS sale_dispute_approvals (
  id                  INTEGER PRIMARY KEY AUTOINCREMENT,
  dispute_id          INTEGER NOT NULL REFERENCES sale_disputes(id),
  approval_role       TEXT NOT NULL CHECK (approval_role IN ('owner','supervisor')),
  approved_by_id      INTEGER NOT NULL REFERENCES users(id),
  approved_by_name    TEXT NOT NULL,
  approved_at         TEXT NOT NULL,
  UNIQUE(dispute_id, approval_role)
);

-- One linked final reversal/void event. A completed request or an Owner's dispute resolution is its source.
CREATE TABLE IF NOT EXISTS sale_void_records (
  id                  INTEGER PRIMARY KEY AUTOINCREMENT,
  sale_id             INTEGER NOT NULL REFERENCES sales(id),
  request_id          INTEGER UNIQUE REFERENCES sale_void_requests(id),
  dispute_id          INTEGER REFERENCES sale_disputes(id),
  result_kind         TEXT NOT NULL CHECK (result_kind IN ('void','reversed')),
  amount_paisa        INTEGER NOT NULL CHECK (amount_paisa >= 0),
  linked_return_count INTEGER NOT NULL DEFAULT 0 CHECK (linked_return_count >= 0),
  return_codes        TEXT NOT NULL DEFAULT '',
  reason_text         TEXT NOT NULL CHECK (length(trim(reason_text)) >= 3),
  completed_by_id     INTEGER NOT NULL REFERENCES users(id),
  completed_by_name   TEXT NOT NULL,
  created_at          TEXT NOT NULL,
  CHECK (request_id IS NOT NULL OR dispute_id IS NOT NULL)
);
CREATE INDEX IF NOT EXISTS idx_sale_void_records_sale ON sale_void_records(sale_id, id);
CREATE UNIQUE INDEX IF NOT EXISTS idx_sale_void_records_one_per_sale ON sale_void_records(sale_id);

CREATE TABLE IF NOT EXISTS sale_void_return_links (
  id                  INTEGER PRIMARY KEY AUTOINCREMENT,
  void_record_id      INTEGER NOT NULL REFERENCES sale_void_records(id),
  return_id           INTEGER NOT NULL REFERENCES sale_returns(id),
  UNIQUE(void_record_id, return_id)
);

CREATE TABLE IF NOT EXISTS sale_void_provisional_links (
  id                  INTEGER PRIMARY KEY AUTOINCREMENT,
  void_record_id      INTEGER NOT NULL REFERENCES sale_void_records(id),
  provisional_return_id INTEGER NOT NULL REFERENCES provisional_returns(id),
  UNIQUE(void_record_id, provisional_return_id)
);

-- These are ledger events, not edits to a bill or the customer's stored opening balance.
CREATE TABLE IF NOT EXISTS sale_void_customer_adjustments (
  id                  INTEGER PRIMARY KEY AUTOINCREMENT,
  void_record_id      INTEGER NOT NULL UNIQUE REFERENCES sale_void_records(id),
  sale_id             INTEGER NOT NULL REFERENCES sales(id),
  customer_id         INTEGER NOT NULL REFERENCES customers(id),
  amount_paisa        INTEGER NOT NULL CHECK (amount_paisa > 0),
  reason_text         TEXT NOT NULL CHECK (length(trim(reason_text)) >= 3),
  user_id             INTEGER NOT NULL REFERENCES users(id),
  user_name           TEXT NOT NULL,
  created_at          TEXT NOT NULL
);

CREATE TABLE IF NOT EXISTS customer_dispute_adjustments (
  id                  INTEGER PRIMARY KEY AUTOINCREMENT,
  resolution_id       INTEGER NOT NULL UNIQUE REFERENCES sale_dispute_resolutions(id),
  dispute_id          INTEGER NOT NULL REFERENCES sale_disputes(id),
  sale_id             INTEGER NOT NULL REFERENCES sales(id),
  customer_id         INTEGER NOT NULL REFERENCES customers(id),
  amount_paisa        INTEGER NOT NULL CHECK (amount_paisa > 0),
  reason_text         TEXT NOT NULL CHECK (length(trim(reason_text)) >= 3),
  user_id             INTEGER NOT NULL REFERENCES users(id),
  user_name           TEXT NOT NULL,
  created_at          TEXT NOT NULL
);

CREATE TRIGGER IF NOT EXISTS sale_void_requests_no_update BEFORE UPDATE ON sale_void_requests BEGIN SELECT RAISE(ABORT, 'Sale void requests are immutable'); END;
CREATE TRIGGER IF NOT EXISTS sale_void_requests_no_delete BEFORE DELETE ON sale_void_requests BEGIN SELECT RAISE(ABORT, 'Sale void requests are immutable'); END;
CREATE TRIGGER IF NOT EXISTS sale_void_approvals_no_update BEFORE UPDATE ON sale_void_approvals BEGIN SELECT RAISE(ABORT, 'Sale void approvals are immutable'); END;
CREATE TRIGGER IF NOT EXISTS sale_void_approvals_no_delete BEFORE DELETE ON sale_void_approvals BEGIN SELECT RAISE(ABORT, 'Sale void approvals are immutable'); END;
CREATE TRIGGER IF NOT EXISTS sale_disputes_no_update BEFORE UPDATE ON sale_disputes BEGIN SELECT RAISE(ABORT, 'Sale disputes are immutable'); END;
CREATE TRIGGER IF NOT EXISTS sale_disputes_no_delete BEFORE DELETE ON sale_disputes BEGIN SELECT RAISE(ABORT, 'Sale disputes are immutable'); END;
CREATE TRIGGER IF NOT EXISTS sale_dispute_notes_no_update BEFORE UPDATE ON sale_dispute_notes BEGIN SELECT RAISE(ABORT, 'Sale dispute notes are immutable'); END;
CREATE TRIGGER IF NOT EXISTS sale_dispute_notes_no_delete BEFORE DELETE ON sale_dispute_notes BEGIN SELECT RAISE(ABORT, 'Sale dispute notes are immutable'); END;
CREATE TRIGGER IF NOT EXISTS sale_dispute_resolutions_no_update BEFORE UPDATE ON sale_dispute_resolutions BEGIN SELECT RAISE(ABORT, 'Sale dispute resolutions are immutable'); END;
CREATE TRIGGER IF NOT EXISTS sale_dispute_resolutions_no_delete BEFORE DELETE ON sale_dispute_resolutions BEGIN SELECT RAISE(ABORT, 'Sale dispute resolutions are immutable'); END;
CREATE TRIGGER IF NOT EXISTS sale_dispute_approvals_no_update BEFORE UPDATE ON sale_dispute_approvals BEGIN SELECT RAISE(ABORT, 'Sale dispute approvals are immutable'); END;
CREATE TRIGGER IF NOT EXISTS sale_dispute_approvals_no_delete BEFORE DELETE ON sale_dispute_approvals BEGIN SELECT RAISE(ABORT, 'Sale dispute approvals are immutable'); END;
CREATE TRIGGER IF NOT EXISTS sale_void_records_no_update BEFORE UPDATE ON sale_void_records BEGIN SELECT RAISE(ABORT, 'Sale void records are immutable'); END;
CREATE TRIGGER IF NOT EXISTS sale_void_records_no_delete BEFORE DELETE ON sale_void_records BEGIN SELECT RAISE(ABORT, 'Sale void records are immutable'); END;
CREATE TRIGGER IF NOT EXISTS sale_void_return_links_no_update BEFORE UPDATE ON sale_void_return_links BEGIN SELECT RAISE(ABORT, 'Sale void return links are immutable'); END;
CREATE TRIGGER IF NOT EXISTS sale_void_return_links_no_delete BEFORE DELETE ON sale_void_return_links BEGIN SELECT RAISE(ABORT, 'Sale void return links are immutable'); END;
CREATE TRIGGER IF NOT EXISTS sale_void_provisional_links_no_update BEFORE UPDATE ON sale_void_provisional_links BEGIN SELECT RAISE(ABORT, 'Sale void provisional links are immutable'); END;
CREATE TRIGGER IF NOT EXISTS sale_void_provisional_links_no_delete BEFORE DELETE ON sale_void_provisional_links BEGIN SELECT RAISE(ABORT, 'Sale void provisional links are immutable'); END;
CREATE TRIGGER IF NOT EXISTS sale_void_customer_adjustments_no_update BEFORE UPDATE ON sale_void_customer_adjustments BEGIN SELECT RAISE(ABORT, 'Sale void customer adjustments are immutable'); END;
CREATE TRIGGER IF NOT EXISTS sale_void_customer_adjustments_no_delete BEFORE DELETE ON sale_void_customer_adjustments BEGIN SELECT RAISE(ABORT, 'Sale void customer adjustments are immutable'); END;
CREATE TRIGGER IF NOT EXISTS customer_dispute_adjustments_no_update BEFORE UPDATE ON customer_dispute_adjustments BEGIN SELECT RAISE(ABORT, 'Customer dispute adjustments are immutable'); END;
CREATE TRIGGER IF NOT EXISTS customer_dispute_adjustments_no_delete BEFORE DELETE ON customer_dispute_adjustments BEGIN SELECT RAISE(ABORT, 'Customer dispute adjustments are immutable'); END;

-- Serialize duplicate-dispute creation at the database boundary as well as in the service.
CREATE TRIGGER IF NOT EXISTS sale_disputes_one_open_per_sale
BEFORE INSERT ON sale_disputes
WHEN EXISTS (
  SELECT 1 FROM sale_disputes d
  WHERE d.sale_id = NEW.sale_id
    AND NOT EXISTS (SELECT 1 FROM sale_dispute_resolutions r
                    WHERE r.dispute_id = d.id AND r.outcome <> 'escalated')
)
BEGIN SELECT RAISE(ABORT, 'This sale already has an open dispute'); END;
