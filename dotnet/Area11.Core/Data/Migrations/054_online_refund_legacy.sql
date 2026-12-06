-- ============================================================================
-- 054 - WHAT THE EXISTING ROWS MEAN (owner, Part 4: the refund and "one id once")
-- ============================================================================
-- Two separate questions, one file, because both are about rows that already exist:
--
--   1. An ONLINE REFUND added `refund_method` in 050, but every refund row written before
--      Part 4 has NULL there. NULL and 'cash' are not the same fact: a cashier reading the
--      returns history must be able to tell "made before the method existed" from "the counter
--      chose cash". Leaving NULL alone keeps that difference - so this file does NOT stamp
--      'cash' over the old rows by default. It only does so where the row itself already says
--      money left the drawer (`cash_refund_paisa > 0`), because that IS cash by definition.
--
--   2. "One transaction id, once - always" (the owner's own tightening). The program now
--      refuses a wallet id that any earlier line already used. Older books may already hold
--      the same id twice (nothing used to stop them). Those rows are NOT edited - a hand that
--      quietly rewrites money is worse than a note - and they are marked here with
--      `duplicate_at_write = 1` so BookCheck will not call the past a fault for ever. Every
--      NEW duplicate is refused by the program, and BookCheck reports any unmarked one.
--
-- Only tables from 001/002 are touched (sales, online_entries), which is the rule every file
-- after 050 must obey.
--
-- Numbering: this is the third file of one idea (052 and 053 are notes that say why), because the
-- gate requires contiguous numbers and splitting the work across three files to fill them would
-- be worse than two honest notes.

-- ---------------------------------------------------------------------------
-- 1. The refund's method on rows that already exist
-- ---------------------------------------------------------------------------
UPDATE sale_returns
SET refund_method = 'cash'
WHERE IFNULL(refund_method, '') = ''
  AND IFNULL(cash_refund_paisa, 0) > 0;

-- The wallet an online refund will go back through. It has to live on the refund row itself:
-- the first design read it back from the wallet's own "owed" line, and that line had to be
-- REMOVED because it invented money arriving in the wallet. A refund whose wallet can only be
-- found by looking at a row that must not exist is a refund that can never be paid.
ALTER TABLE sale_returns ADD COLUMN refund_tag TEXT;

-- ---------------------------------------------------------------------------
-- 2. "Because I said so, not by law" - the rows that cannot vouch for a unique id
-- ---------------------------------------------------------------------------
ALTER TABLE online_entries ADD COLUMN duplicate_at_write INTEGER NOT NULL DEFAULT 0;

-- A line whose own id is held by another line, written before this rule existed. The earliest
-- line keeps the id (it was the first claim); every later repeat is marked, and the mark is what
-- BookCheck reads. The line's money is not touched: only the note about its id changes.
UPDATE online_entries
SET duplicate_at_write = 1
WHERE direction IN ('in', 'opening', 'transfer_in')
  AND IFNULL(txn_ref, '') <> ''
  AND id > (
      SELECT MIN(o2.id) FROM online_entries o2
      WHERE o2.txn_ref = online_entries.txn_ref
        AND o2.direction IN ('in', 'opening', 'transfer_in')
  );

CREATE INDEX IF NOT EXISTS idx_online_txn_ref ON online_entries(txn_ref);
