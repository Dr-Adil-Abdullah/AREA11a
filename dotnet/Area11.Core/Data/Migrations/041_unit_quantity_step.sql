-- PT-131 / D-125 (portion 5): the counter cart's +/- step is a property of the managed unit row.
-- Append-only: every existing unit keeps working with the owner-decided default; whole-only units
-- step by a whole number so the +/- buttons can never break the whole-unit stock rule.
ALTER TABLE units ADD COLUMN qty_step REAL NOT NULL DEFAULT 0.25;

-- The built-in whole-only seed rows start at 1. A later rename keeps this value.
UPDATE units SET qty_step = 1 WHERE whole_only = 1;
