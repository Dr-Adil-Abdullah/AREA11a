-- ================= THE DRAWER CHANGED HANDS: WHO ACCEPTED IT =================
-- Roman point 1 (owner, 2026-12-03). Until today a handover named the person taking the drawer
-- but never asked that person for anything: the giver picked a name from a drop-down and the
-- books said the drawer changed hands. The owner's words: "the next person must give his own
-- password, and before the password he must be shown how much money is in the drawer, so nobody
-- is handed a drawer against his will."
--
-- So every handover now needs a proof and a record of the answer:
--   * `accepted = 1` - the receiver typed his own password/PIN and saw the numbers first;
--   * `accepted = 0` - he refused, or cancelled, or gave the wrong secret enough times. **The row
--     is still written**, because "which person was offered the drawer and said no" is exactly the
--     question a shop asks later. Nothing is ever deleted (owner's standing rule).
--
-- Why the money numbers are copied into this row and not read from `shifts` later: the shift row is
-- the books, and books can be corrected (a time correction, a later fix). The acceptance is a
-- witness statement - what THIS person was actually shown on the screen at that second. If the two
-- ever disagree, the difference itself is the finding. So the seven drawer lines and the counted
-- figure are frozen here at acceptance time.
--
-- `opened_shift_id` is the shift that was being given away; `next_shift_id` is the drawer that was
-- opened with the counted money (NULL when the receiver refused, because nothing was opened).
CREATE TABLE IF NOT EXISTS shift_handover_acceptances (
    id                   INTEGER PRIMARY KEY AUTOINCREMENT,
    taken_at             TEXT    NOT NULL,
    from_user_id         INTEGER,
    from_name            TEXT    NOT NULL,
    to_user_id           INTEGER NOT NULL,
    to_name              TEXT    NOT NULL,
    accepted             INTEGER NOT NULL,
    opening_float_paisa  INTEGER NOT NULL,
    cash_sales_paisa     INTEGER NOT NULL,
    cash_collections_paisa INTEGER NOT NULL,
    supplier_cash_in_paisa INTEGER NOT NULL,
    supplier_cash_out_paisa INTEGER NOT NULL,
    cash_refunds_paisa   INTEGER NOT NULL,
    expenses_paisa       INTEGER NOT NULL,
    drawings_paisa       INTEGER NOT NULL,
    expected_paisa       INTEGER NOT NULL,
    counted_paisa        INTEGER NOT NULL,
    difference_paisa     INTEGER NOT NULL,
    reason               TEXT,
    opened_shift_id      INTEGER,
    next_shift_id        INTEGER,
    CHECK (accepted IN (0, 1)),
    CHECK (counted_paisa >= 0),
    CHECK (difference_paisa = counted_paisa - expected_paisa)
);

-- The desk question is "what did this person accept lately", newest first.
CREATE INDEX IF NOT EXISTS idx_shift_acceptances_to
    ON shift_handover_acceptances(to_user_id, taken_at);

-- And the drawer question is "who accepted this drawer", by the shift it came from.
CREATE INDEX IF NOT EXISTS idx_shift_acceptances_shift
    ON shift_handover_acceptances(opened_shift_id);
