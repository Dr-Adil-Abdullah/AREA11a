-- ============================================================================
-- 051 - SETTLING A MONEY DIFFERENCE (owner, points 8, 20 and 21)
-- ============================================================================
-- WHY THIS IS A NEW TABLE AND NOT A COLUMN ON 030's `shift_discrepancies`
-- ---------------------------------------------------------------------------
-- The first attempt added a `kind` column to `shift_discrepancies`. The Windows CI caught
-- why that cannot work here, and the reason is worth writing down so nobody retries it:
--
--   A test fixture builds an *old shop* by running every migration EXCEPT 029 and 030, and
--   then lands 029 and 030 last. In that order a file numbered 050 or later runs BEFORE
--   `shift_discrepancies` exists, so `ALTER TABLE shift_discrepancies` dies with
--   "no such table". Putting the ALTER behind a guard is worse: the column would then only
--   appear for shops that already had 030, and two shops would end up with two schemas.
--
--   Everything that existed up to 049 avoided this by touching only tables from 001. A
--   migration numbered after 050 cannot touch a 030 table at all - not by choice, by
--   construction. So the settlement gets its own table, and 030's contract is not merely
--   "not broken", it is untouched.

-- ---------------------------------------------------------------------------
-- 1. THE SETTLEMENT (who decided, why, and which kind of difference)
-- ---------------------------------------------------------------------------
-- Owner, point 8: "a counting mistake changes no money and has no limit; a real difference
-- changes the balance, up to the limit." The two kinds are decided by a PERSON after a
-- recount - the system only shows the difference and offers the two doors.
--
-- This table is the decision record. It does not move money by itself; Part 6 reads it and
-- writes the shift's balance, and the black box keeps every row.
--
--   kind = 'count'  - the money was there after all (a note under the tray): no balance
--                     change, no limit, and `difference_paisa` may be anything including 0;
--   kind = 'real'   - the money is really gone (a bank fee, a loss): the balance follows it.
--
-- `side` names WHICH half was counted - the owner ruled that cash and online are counted
-- separately and have separate limits, so a settlement must never be ambiguous about which
-- one it was.
CREATE TABLE IF NOT EXISTS shift_difference_settlements (
  id               INTEGER PRIMARY KEY AUTOINCREMENT,
  shift_id         INTEGER NOT NULL REFERENCES shifts(id),
  stage            TEXT NOT NULL DEFAULT 'closing',      -- opening | closing
  side             TEXT NOT NULL,                        -- cash | online   (counted separately)
  kind             TEXT NOT NULL,                        -- count | real
  expected_paisa   INTEGER NOT NULL DEFAULT 0,
  counted_paisa    INTEGER NOT NULL DEFAULT 0,
  difference_paisa INTEGER NOT NULL DEFAULT 0,           -- counted - expected, kept as written
  limit_paisa      INTEGER NOT NULL DEFAULT 0,           -- the limit that applied to this person
  reason           TEXT NOT NULL,
  user_id          INTEGER,
  user_name        TEXT,
  created_at       TEXT NOT NULL DEFAULT (datetime('now','localtime')),
  CHECK (side IN ('cash', 'online')),
  CHECK (kind IN ('count', 'real')),
  CHECK (difference_paisa = counted_paisa - expected_paisa),
  CHECK (length(trim(reason)) >= 3)
);
CREATE INDEX IF NOT EXISTS idx_shift_settlements_shift ON shift_difference_settlements(shift_id, created_at);
CREATE INDEX IF NOT EXISTS idx_shift_settlements_kind  ON shift_difference_settlements(kind, created_at);

-- ---------------------------------------------------------------------------
-- 2. THE HANDOVER RECEIPT NAMES THE TRANSFERS (owner, point 6)
-- ---------------------------------------------------------------------------
-- 048 froze seven amounts so the person taking the drawer could see exactly what he was
-- accepting. A move between the drawer and a wallet changes the drawer, so a receipt
-- without those two numbers would not add up: the money would sit in the drawer and nowhere
-- on the paper. Both are defaulted, so every existing acceptance keeps its numbers.
--
-- 048's table is created by 048, which DOES run in the old-shop fixture (only 029/030 are
-- held back), so this one is safe.
ALTER TABLE shift_handover_acceptances ADD COLUMN transfer_in_paisa  INTEGER NOT NULL DEFAULT 0;
ALTER TABLE shift_handover_acceptances ADD COLUMN transfer_out_paisa INTEGER NOT NULL DEFAULT 0;
