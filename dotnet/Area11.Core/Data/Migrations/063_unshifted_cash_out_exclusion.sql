-- Keep cash expenses and owner drawings made outside an active drawer out of every shift count.
-- Legacy rows remain eligible for the date-window fallback; new unshifted cash rows set this flag.
ALTER TABLE expenses
  ADD COLUMN shift_excluded INTEGER NOT NULL DEFAULT 0 CHECK (shift_excluded IN (0, 1));
ALTER TABLE owner_drawings
  ADD COLUMN shift_excluded INTEGER NOT NULL DEFAULT 0 CHECK (shift_excluded IN (0, 1));

CREATE INDEX IF NOT EXISTS idx_expenses_shift_exclusion_date
  ON expenses(shift_excluded, shift_id, date);
CREATE INDEX IF NOT EXISTS idx_owner_drawings_shift_exclusion_date
  ON owner_drawings(shift_excluded, shift_id, date);
