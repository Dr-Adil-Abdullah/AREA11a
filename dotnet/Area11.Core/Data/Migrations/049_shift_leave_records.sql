-- ================= THE DRAWER WAS LEFT OPEN: WHO WALKED AWAY, AND WHEN =================
-- Roman point 1, second half (owner's eight answers, all A - D-147/D-148). Until this table the
-- program had only a note in settings ("left open by X at T", SessionHandover) that the next
-- sign-in had to *remember* to clear, and no proof that anybody had been warned at all. The owner's
-- words: "let the shop run, but let it run in writing" - and his ruling that the warning must not
-- stop the shop: a person may always leave, and when he does, the shop keeps a witness row.
--
-- Two rules meet here and must never drift apart:
--
--   1. **No row, no exit** (his answer 7A). The caller writes this row inside the same transaction
--      as the decision to leave. If the write fails, the exit is refused; there is no leave without
--      evidence.
--   2. **No row, no takeover** (his answer 4A). The next person - anybody who holds Cash - may take
--      the drawer over ONLY when a row for that drawer exists. Without it the drawer can only be
--      closed by the person who opened it (or the owner/manager), through the normal close. That is
--      what keeps an owner password out of the model and keeps a drawer from being snatched.
--
-- Why the money is frozen here instead of being read from `shifts` later: `shift_leave_records` is a
-- witness statement - what this person was shown on the screen at that second. The shift row is the
-- books, and books can be corrected (a time fix, a later adjustment). If the two ever disagree, the
-- difference itself is the finding. Exactly the reasoning behind 048's acceptance rows.
--
-- `door` says which of the three ways out was used:
--   * 'logout'        - the Sign out button on the shell;
--   * 'close'         - the app's own window closed;
--   * 'login_window'  - the sign-in window closed (nobody is signed in; the row still names the
--                       drawer's owner, because that is whose money is in the drawer);
--   * 'crash'         - nobody pressed anything: the app was killed, the power went, Windows shut
--                       down. Written at the next sign-in so the takeover door is not locked for
--                       ever by a power cut (see the spec, risk 2). It claims no button was
--                       pressed - `how = 'not_stated'` is the only value allowed with it.
--
-- `how` says what the person actually did:
--   * 'anyway'     - "leave anyway" (پھر بھی لاگ آؤٹ کرو);
--   * 'cross'      - the X on the box - the same thing, never silent;
--   * 'not_stated' - evidence with no button behind it: the 'crash' door, and nothing else.
--
-- `taken_over_*` are filled by the takeover transaction that closes this drawer. A row is never
-- deleted and never rewritten (owner's standing rule); the takeover only ADDS the three columns.
CREATE TABLE IF NOT EXISTS shift_leave_records (
    id                 INTEGER PRIMARY KEY AUTOINCREMENT,
    left_at            TEXT    NOT NULL,
    shift_id           INTEGER NOT NULL,
    user_id            INTEGER,
    user_name          TEXT    NOT NULL,
    expected_paisa     INTEGER NOT NULL,
    door               TEXT    NOT NULL,
    how                TEXT    NOT NULL,
    warning_shown      INTEGER NOT NULL,
    taken_over_at      TEXT,
    taken_over_by      INTEGER,
    taken_over_by_name TEXT,
    taken_over_paisa   INTEGER,
    CHECK (expected_paisa >= 0),
    CHECK (warning_shown IN (0, 1)),
    CHECK (door IN ('logout', 'close', 'login_window', 'crash')),
    CHECK (how IN ('anyway', 'cross', 'not_stated')),
    -- A crash row can only be 'not_stated' (nothing was pressed), and 'not_stated' can only be a
    -- crash row. Every deliberate exit was seen by a person and has a button behind it.
    CHECK ((door = 'crash') = (how = 'not_stated')),
    -- A takeover names the person and the money, or nothing at all - never half of it.
    CHECK ((taken_over_at IS NULL) = (taken_over_by IS NULL)
       AND (taken_over_at IS NULL) = (taken_over_paisa IS NULL)),
    CHECK (taken_over_paisa IS NULL OR taken_over_paisa >= 0)
);

-- One live (not yet taken over) row per drawer. Two "leave anyway" presses on the same drawer are
-- not two pieces of evidence: the second one is answered with a sentence on the screen, not with a
-- duplicate row (the spec, step 3). Once a takeover has happened the index no longer covers the row,
-- because the history of that drawer is closed.
CREATE UNIQUE INDEX IF NOT EXISTS idx_shift_leave_one_live
    ON shift_leave_records(shift_id) WHERE taken_over_at IS NULL;

-- The bell question: "which drawers were walked away from and are still open", newest first.
CREATE INDEX IF NOT EXISTS idx_shift_leave_at ON shift_leave_records(left_at);

-- The person question: "what did this person leave behind lately".
CREATE INDEX IF NOT EXISTS idx_shift_leave_user ON shift_leave_records(user_id, left_at);
