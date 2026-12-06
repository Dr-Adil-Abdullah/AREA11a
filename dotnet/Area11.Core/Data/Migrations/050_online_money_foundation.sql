-- =====================================================================================
-- 050 - ONLINE MONEY, FOUNDATION (owner's decisions, twenty-three points)
-- =====================================================================================
-- The owner's words, and what each one becomes here. NOTHING in this file changes an
-- existing number. Every statement is an added table or an added column WITH a default,
-- so a shop that already has real bills keeps the same drawer, the same seven shift
-- lines and the same `shift_discrepancies` CHECK contract that migration 030 wrote.
--
--   point 5  "the online balance is separate from the drawer"          -> online_entries
--   point 6  "two entries, one transfer_id; never negative"            -> transfer_id, fee_paisa
--   point 7  "the refund method is chosen when the money is handed"    -> sale_returns.online_refund_paisa + refund_method
--   point 11 "***12345 on screen, the whole number in the black box"   -> sender/receiver account columns
--   point 12 "the owner's khata is a customer's khata"                 -> customers.is_owner
--   point 16 "VIP is tied to price - use a separate mark + a crown"    -> customers.is_owner, NEVER category='vip'
--   point 20 "a zero difference cannot live in shift_discrepancies"    -> shift_notes
--   point 8  "a real difference changes the balance; a counting mistake does not"
--                                                                      -> shift_discrepancies.kind
--
-- WHY THE NUMBERS ARE PLAIN TEXT AND NOT SECRETS (owner's ruling, this round): in Pakistan
-- an Easypaisa account IS the mobile number, every shop already has it, and the owner
-- called the earlier "encrypt everything" idea a waste. The protection is a SCREEN rule
-- (`***12345` on view, the whole value while editing, the whole value in the black box),
-- never a lock in the file. So these columns are ordinary TEXT and the cloud copy is
-- exactly as it always was - no key, no wrapper, no masked zero pretending to be data.
--
-- WHY THERE IS NO `balance` COLUMN: the owner ruled that the balance is worked out from
-- the entries every time (opening + in - out). A stored balance is a second truth, and a
-- second truth is how a drawer starts lying. The "never below zero" rule therefore lives
-- in code, inside the same transaction as the write, and Part 2 tests it.

-- ======================= 1. THE ONLINE BOOK (single home) ============================
CREATE TABLE IF NOT EXISTS online_entries (
  id                  INTEGER PRIMARY KEY AUTOINCREMENT,
  date                TEXT NOT NULL DEFAULT (datetime('now','localtime')),
  tag                 TEXT NOT NULL,                -- easypaisa | jazzcash | bank | free text
  direction           TEXT NOT NULL,                -- in | out | opening | transfer_in | transfer_out | fee
  amount_paisa        INTEGER NOT NULL DEFAULT 0,
  fee_paisa           INTEGER NOT NULL DEFAULT 0,   -- point 6: 10,000 transfer + 50 fee = two traceable lines
  transfer_id         TEXT,                         -- point 6: the two halves of a tag move share this
  cause               TEXT NOT NULL DEFAULT 'manual',
                    -- sale | purchase | refund | expense | drawing | owner_return | collection |
                    -- transfer | opening | manual
  sale_id             INTEGER REFERENCES sales(id),
  purchase_id         INTEGER REFERENCES purchases(id),
  return_id           INTEGER REFERENCES sale_returns(id),
  customer_id         INTEGER REFERENCES customers(id),   -- the owner's khata is a customer (point 12)
  supplier_id         INTEGER REFERENCES suppliers(id),
  expense_id          INTEGER REFERENCES expenses(id),
  drawing_id          INTEGER REFERENCES owner_drawings(id),
  -- point 21: the shift column lives HERE and only here. The seven drawer lines keep
  -- reading by time; this column is for the close-shift list and the black-box filter.
  shift_id            INTEGER REFERENCES shifts(id),
  -- point 11: account/mobile numbers, plain text, masked by the screen, whole in the box.
  sender_name         TEXT,
  sender_mobile       TEXT,
  sender_account_no   TEXT,
  receiver_name       TEXT,
  receiver_mobile     TEXT,
  receiver_account_no TEXT,
  confirmed           INTEGER NOT NULL DEFAULT 1,   -- 0 = "I sent it", not confirmed yet (parked bill)
  txn_ref             TEXT,                         -- the wallet's own reference
  note                TEXT,
  user_id             INTEGER,
  user_name           TEXT,
  created_at          TEXT NOT NULL DEFAULT (datetime('now','localtime'))
);
CREATE INDEX IF NOT EXISTS idx_online_entries_date     ON online_entries(date);
CREATE INDEX IF NOT EXISTS idx_online_entries_tag      ON online_entries(tag, date);
CREATE INDEX IF NOT EXISTS idx_online_entries_shift    ON online_entries(shift_id);
CREATE INDEX IF NOT EXISTS idx_online_entries_sale     ON online_entries(sale_id);
CREATE INDEX IF NOT EXISTS idx_online_entries_customer ON online_entries(customer_id);
CREATE INDEX IF NOT EXISTS idx_online_entries_transfer ON online_entries(transfer_id);

-- ======================= 2. THE MIRROR IN `payments` ================================
-- Point 5 + the Part-2 design the owner approved: the online book is the home, but every
-- online line ALSO has a `payments` row with method='online' and a link back. That is
-- what keeps BookCheck, receipts, sales history and the cloud copy reading the table they
-- have always read - no reader has to learn a new home.
-- NULL means "not an online row"; an ordinary cash/card payment keeps NULL forever.
ALTER TABLE payments ADD COLUMN online_entry_id INTEGER REFERENCES online_entries(id);
CREATE INDEX IF NOT EXISTS idx_payments_online_entry ON payments(online_entry_id);

-- ======================= 3. REFUND METHOD (point 7) =================================
-- `cash_refund_paisa` (migration 017) already means "money that actually left the drawer".
-- It is NOT touched: every existing report keeps the number it had. The two new columns
-- answer the question 017 could not: when the customer takes the money on the wallet
-- instead of in cash, the drawer must not move at all.
-- refund_method: cash | online | product | split   (chosen AT THE COUNTER, at refund time)
ALTER TABLE sale_returns ADD COLUMN online_refund_paisa INTEGER NOT NULL DEFAULT 0;
ALTER TABLE sale_returns ADD COLUMN refund_method TEXT;

-- ======================= 4. A METHOD ON SPENDING (point 7 of this round) =============
-- `expenses` had no method at all; the whole amount was subtracted from the drawer even
-- when it left a wallet. `owner_drawings.type` is cash|goods (money vs goods) and stays
-- exactly as it is - the new column is the METHOD, and it is NULL for a goods drawing
-- because nothing was paid.
-- An online expense therefore leaves the drawer untouched and appears on the shift as its
-- own line (point 7), so the owner sees it instead of a silent zero.
ALTER TABLE expenses ADD COLUMN paid_method TEXT NOT NULL DEFAULT 'cash';
ALTER TABLE owner_drawings ADD COLUMN paid_method TEXT;

-- ======================= 5. THE OWNER'S OWN KHATA (points 12, 16) ===================
-- Point 12: the owner is a customer - one row in `customers`, hidden from the list, with
-- the same khata arithmetic as anybody else. No new ledger table.
-- Point 16: the owner must NOT become a VIP, because VIP moves the selling price
-- (SaleService picks VipPaisa). `is_owner` is a separate mark with a crown in the UI and
-- touches no price anywhere.
ALTER TABLE customers ADD COLUMN is_owner INTEGER NOT NULL DEFAULT 0;
CREATE INDEX IF NOT EXISTS idx_customers_is_owner ON customers(is_owner) WHERE is_owner = 1;

-- ======================= 6. COUNTING MISTAKE vs REAL DIFFERENCE (points 8, 20) ======
-- 030's contract is kept intact: `difference_paisa <> 0` still holds, a row still needs a
-- written reason, and both stages still exist. The new column only says WHAT the money
-- difference is, once a person has decided it after recounting:
--   'real'  - the money is really gone (a bank fee, a loss) -> the balance follows it;
--   'count' - a counting/slip mistake that a recount explained -> no balance change.
-- A difference that a recount explained down to ZERO cannot live in that table at all
-- (its CHECK forbids it), so point 20 adds `shift_notes` for exactly that witness.
ALTER TABLE shift_discrepancies ADD COLUMN kind TEXT NOT NULL DEFAULT 'real';

CREATE TABLE IF NOT EXISTS shift_notes (
  id          INTEGER PRIMARY KEY AUTOINCREMENT,
  shift_id    INTEGER NOT NULL REFERENCES shifts(id),
  stage       TEXT NOT NULL DEFAULT 'closing',      -- opening | closing | online
  expected_paisa INTEGER NOT NULL DEFAULT 0,
  counted_paisa  INTEGER NOT NULL DEFAULT 0,
  note        TEXT NOT NULL,
  user_id     INTEGER,
  user_name   TEXT,
  created_at  TEXT NOT NULL DEFAULT (datetime('now','localtime')),
  CHECK (length(trim(note)) >= 3)
);
CREATE INDEX IF NOT EXISTS idx_shift_notes_shift ON shift_notes(shift_id, created_at);

-- ======================= 7. TRANSFER IN THE DRAWER (point 6) ========================
-- 048 froze seven amounts for the handover acceptance. A drawer-to-wallet or wallet-to-
-- drawer move changes the drawer, so the acceptance has to name those two amounts too or
-- the receipt handed to the next person would not add up. Two columns, both defaulted.
ALTER TABLE shift_handover_acceptances ADD COLUMN transfer_in_paisa  INTEGER NOT NULL DEFAULT 0;
ALTER TABLE shift_handover_acceptances ADD COLUMN transfer_out_paisa INTEGER NOT NULL DEFAULT 0;
