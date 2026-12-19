-- ============================================================================
-- 055 - WHICH WALLET, AND WHAT THE DRAWER DID ABOUT IT (Part 6b)
-- ============================================================================
-- Two gaps that only showed up when Part 6b was wired to the shift page.
--
-- 1. A DIFFERENCE IS PER WALLET, SO THE ROW MUST SAY WHICH WALLET
-- ---------------------------------------------------------------------------
-- 051 stores `side` (cash | online) and that was enough while nothing could be
-- settled. But the owner's Part 6b rule is that EVERY wallet is counted on its
-- own: Easypaisa can be short while JazzCash is exact, and settling "online"
-- without naming the wallet is a decision that cannot be read back - the next
-- person sees "online: real, -300" and cannot tell which of the two wallets the
-- shop lost the money in. `tag` is that missing word.
--
--   * cash rows keep it empty ('') - the drawer is one drawer, not a tag;
--   * online rows carry the wallet's own name, lower-case, exactly as
--     `online_entries.tag` stores it;
--   * the default is '' so 051's rows (and every row a caller writes without a
--     tag) stay valid and read the same as before.
--
-- 2. THE DRAWER NEEDS A PLACE TO SAY "THE MONEY IS BACK"
-- ---------------------------------------------------------------------------
-- 051's own comment says "Part 6 reads it and writes the shift's balance", and
-- that was still not true when this file was written: a real cash difference
-- settled to zero the expected figure, but nothing recorded the adjustment, so
-- the next person to look could not tell a settled shift from one that was never
-- recounted. An online difference needs no such column - it has a ledger row -
-- but the drawer has no ledger, so its settled adjustment is stored on the shift.
--
-- `cash_settled_paisa` is the SUM of the real cash settlements applied to the
-- shift (a shortfall is negative, an overage positive). Zero means "either no
-- cash difference, or it was a counting mistake" - which is exactly right,
-- because a counting mistake moves nothing.
--
-- Both columns are additive and defaulted: no row is rewritten, no table is
-- rebuilt, and an old shop reads the new schema the same way it read the old one.
-- `shifts` is a 001 table, so this ALTER is legal here (051 explains why a table
-- from 030 cannot be touched after 050 - the old-shop fixture runs 029/030 last).

ALTER TABLE shifts ADD COLUMN cash_settled_paisa INTEGER NOT NULL DEFAULT 0;

ALTER TABLE shift_difference_settlements ADD COLUMN tag TEXT NOT NULL DEFAULT '';

-- Finding "was this shift's Easypaisa half already settled?" is the one query the
-- page and the settle both make, and it must not scan the whole table on a shop
-- that has run for two years.
CREATE INDEX IF NOT EXISTS idx_shift_settlements_tag
  ON shift_difference_settlements(shift_id, side, tag);
