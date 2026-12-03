-- ============== SEVERAL MEDICAL REPS OF ONE COMPANY (owner 2026-12-02, B3) ==============
-- Until today a company carried ONE rep in three columns of `companies` (migration 023, D-61).
-- The owner's words: "a company may have two reps - do they both come on the same day, or on
-- different weeks? Both must be possible, with their own schedule."
--
-- A second rep cannot live in the same three columns, so a small table holds them one row per
-- person. The three old columns are NOT dropped and NOT ignored: SaveRep still writes them, so a
-- shop that never opens the new list keeps exactly the behaviour it had (and the Excel/CSV import
-- and the Products page, which read rep_name, keep working).
--
-- `visit_weeks`: 1 = every week, 2 = every 2nd week, 3 = every 3rd week, NULL = not set. Stored as
-- an integer for the same reason the day is (023): it sorts, it never mistranslates, and the
-- screen and the database cannot disagree about what a value means.
--
-- `active`: a rep who left the agency is deactivated, never deleted - the black box keeps the
-- line that explains him (D-00b), and a re-added person is simply reactivated.
CREATE TABLE IF NOT EXISTS company_reps (
    id          INTEGER PRIMARY KEY AUTOINCREMENT,
    company_id  INTEGER NOT NULL REFERENCES companies(id),
    name        TEXT    NOT NULL,
    phone       TEXT,
    visit_day   INTEGER,
    visit_weeks INTEGER,
    note        TEXT,
    active      INTEGER NOT NULL DEFAULT 1,
    created_at  TEXT    NOT NULL DEFAULT (datetime('now','localtime'))
);

CREATE INDEX IF NOT EXISTS idx_company_reps_company
    ON company_reps(company_id, active, visit_day);
