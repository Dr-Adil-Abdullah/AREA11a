-- Phase 1 financial controls: verified Safe opening, append-only Safe ledger and
-- shift-linked drawer movements. Existing money rows are left untouched.

CREATE TABLE IF NOT EXISTS safe_openings (
  id                       INTEGER PRIMARY KEY CHECK (id = 1),
  opening_paisa            INTEGER NOT NULL CHECK (opening_paisa >= 0),
  denomination_counts_json TEXT NOT NULL CHECK (json_valid(denomination_counts_json)
                                                   AND json_type(denomination_counts_json) = 'object'),
  reason                   TEXT NOT NULL CHECK (length(trim(reason)) >= 3),
  note                     TEXT NOT NULL CHECK (length(trim(note)) >= 3),
  counted_by_id            INTEGER NOT NULL REFERENCES users(id),
  counted_by_name          TEXT NOT NULL CHECK (length(trim(counted_by_name)) > 0),
  verified_by_id           INTEGER NOT NULL REFERENCES users(id),
  verified_by_name         TEXT NOT NULL CHECK (length(trim(verified_by_name)) > 0),
  created_at               TEXT NOT NULL,
  photo_bytes              BLOB,
  CHECK (counted_by_id <> verified_by_id)
);

-- Explicitly nominated verifiers are append-audited by the service. Manager accounts are
-- also treated as the application's Supervisor role; other staff need an Owner nomination.
CREATE TABLE IF NOT EXISTS safe_opening_verifiers (
  user_id          INTEGER PRIMARY KEY REFERENCES users(id),
  designated_by_id INTEGER NOT NULL REFERENCES users(id),
  designated_by_name TEXT NOT NULL,
  designated_at   TEXT NOT NULL,
  active           INTEGER NOT NULL DEFAULT 1 CHECK (active IN (0, 1))
);

CREATE TABLE IF NOT EXISTS cash_movements (
  id                 INTEGER PRIMARY KEY AUTOINCREMENT,
  operation_id       TEXT NOT NULL UNIQUE,
  shift_id           INTEGER NOT NULL REFERENCES shifts(id),
  kind               TEXT NOT NULL CHECK (kind IN ('capital_injection', 'drawing_reversal', 'safe_withdrawal', 'cash_drop')),
  direction          TEXT NOT NULL CHECK (direction IN ('in', 'out')),
  amount_paisa       INTEGER NOT NULL CHECK (amount_paisa > 0),
  drawer_effect_paisa INTEGER NOT NULL,
  related_drawing_id INTEGER REFERENCES owner_drawings(id),
  reason             TEXT NOT NULL CHECK (length(trim(reason)) >= 3),
  note               TEXT NOT NULL CHECK (length(trim(note)) >= 3),
  user_id            INTEGER NOT NULL REFERENCES users(id),
  user_name          TEXT NOT NULL,
  created_at         TEXT NOT NULL,
  CHECK ((direction = 'in' AND drawer_effect_paisa = amount_paisa)
      OR (direction = 'out' AND drawer_effect_paisa = -amount_paisa)),
  CHECK ((kind = 'capital_injection' AND direction = 'in' AND related_drawing_id IS NULL)
      OR (kind = 'drawing_reversal' AND direction = 'in' AND related_drawing_id IS NOT NULL)
      OR (kind = 'safe_withdrawal' AND direction = 'in' AND related_drawing_id IS NULL)
      OR (kind = 'cash_drop' AND direction = 'out' AND related_drawing_id IS NULL))
);
CREATE INDEX IF NOT EXISTS idx_cash_movements_shift ON cash_movements(shift_id, created_at, id);
CREATE INDEX IF NOT EXISTS idx_cash_movements_kind ON cash_movements(kind, created_at, id);
CREATE INDEX IF NOT EXISTS idx_cash_movements_drawing ON cash_movements(related_drawing_id);

CREATE TABLE IF NOT EXISTS safe_variances (
  id                 INTEGER PRIMARY KEY AUTOINCREMENT,
  operation_id       TEXT NOT NULL UNIQUE,
  expected_paisa     INTEGER NOT NULL CHECK (expected_paisa >= 0),
  counted_paisa      INTEGER NOT NULL CHECK (counted_paisa >= 0),
  difference_paisa   INTEGER NOT NULL,
  reason_code        TEXT NOT NULL CHECK (reason_code IN ('counting_error', 'theft_missing', 'document_error', 'unknown', 'other')),
  note               TEXT,
  counted_by_id      INTEGER NOT NULL REFERENCES users(id),
  counted_by_name    TEXT NOT NULL,
  created_at         TEXT NOT NULL,
  CHECK (difference_paisa = counted_paisa - expected_paisa)
);
CREATE INDEX IF NOT EXISTS idx_safe_variances_created ON safe_variances(created_at DESC, id DESC);

CREATE TABLE IF NOT EXISTS safe_ledger_entries (
  id                   INTEGER PRIMARY KEY AUTOINCREMENT,
  operation_id         TEXT NOT NULL UNIQUE,
  kind                 TEXT NOT NULL CHECK (kind IN ('opening', 'cash_drop', 'drawer_withdrawal', 'variance_adjustment')),
  amount_paisa         INTEGER NOT NULL,
  balance_after_paisa  INTEGER NOT NULL CHECK (balance_after_paisa >= 0),
  opening_id           INTEGER UNIQUE REFERENCES safe_openings(id),
  cash_movement_id     INTEGER UNIQUE REFERENCES cash_movements(id),
  variance_id          INTEGER UNIQUE REFERENCES safe_variances(id),
  user_id              INTEGER NOT NULL REFERENCES users(id),
  user_name            TEXT NOT NULL,
  created_at           TEXT NOT NULL,
  note                 TEXT NOT NULL,
  CHECK ((kind = 'opening' AND opening_id IS NOT NULL AND amount_paisa >= 0
          AND cash_movement_id IS NULL AND variance_id IS NULL)
      OR (kind IN ('cash_drop', 'drawer_withdrawal') AND opening_id IS NULL
          AND cash_movement_id IS NOT NULL AND variance_id IS NULL)
      OR (kind = 'variance_adjustment' AND opening_id IS NULL
          AND cash_movement_id IS NULL AND variance_id IS NOT NULL AND amount_paisa <> 0))
);
CREATE INDEX IF NOT EXISTS idx_safe_ledger_created ON safe_ledger_entries(created_at, id);

-- A resolution is an immutable decision event. 'investigate' deliberately leaves the variance
-- open; 'recount' closes only the old count and links it to a new count, which remains open.
CREATE TABLE IF NOT EXISTS safe_variance_resolutions (
  id                    INTEGER PRIMARY KEY AUTOINCREMENT,
  operation_id          TEXT NOT NULL UNIQUE,
  variance_id           INTEGER NOT NULL REFERENCES safe_variances(id),
  action                TEXT NOT NULL CHECK (action IN ('adjust', 'investigate', 'recount')),
  reason                TEXT NOT NULL CHECK (length(trim(reason)) >= 3),
  note                  TEXT,
  adjustment_entry_id  INTEGER REFERENCES safe_ledger_entries(id),
  recount_variance_id  INTEGER REFERENCES safe_variances(id),
  decided_by_id         INTEGER NOT NULL REFERENCES users(id),
  decided_by_name       TEXT NOT NULL,
  created_at            TEXT NOT NULL,
  CHECK ((action = 'adjust' AND adjustment_entry_id IS NOT NULL AND recount_variance_id IS NULL)
      OR (action = 'recount' AND adjustment_entry_id IS NULL AND recount_variance_id IS NOT NULL)
      OR (action = 'investigate' AND adjustment_entry_id IS NULL AND recount_variance_id IS NULL))
);
CREATE INDEX IF NOT EXISTS idx_safe_variance_resolution_variance
  ON safe_variance_resolutions(variance_id, id);

-- The ledger is a black box: later corrections are new linked entries, never edits/deletes.
CREATE TRIGGER IF NOT EXISTS safe_ledger_no_update
BEFORE UPDATE ON safe_ledger_entries BEGIN
  SELECT RAISE(ABORT, 'Safe ledger entries are immutable');
END;
CREATE TRIGGER IF NOT EXISTS safe_ledger_no_delete
BEFORE DELETE ON safe_ledger_entries BEGIN
  SELECT RAISE(ABORT, 'Safe ledger entries are immutable');
END;
CREATE TRIGGER IF NOT EXISTS cash_movements_no_update
BEFORE UPDATE ON cash_movements BEGIN
  SELECT RAISE(ABORT, 'Cash movements are immutable');
END;
CREATE TRIGGER IF NOT EXISTS cash_movements_no_delete
BEFORE DELETE ON cash_movements BEGIN
  SELECT RAISE(ABORT, 'Cash movements are immutable');
END;
CREATE TRIGGER IF NOT EXISTS safe_openings_no_update
BEFORE UPDATE ON safe_openings BEGIN
  SELECT RAISE(ABORT, 'The verified Safe opening is locked');
END;
CREATE TRIGGER IF NOT EXISTS safe_openings_no_delete
BEFORE DELETE ON safe_openings BEGIN
  SELECT RAISE(ABORT, 'The verified Safe opening is locked');
END;
CREATE TRIGGER IF NOT EXISTS safe_variances_no_update
BEFORE UPDATE ON safe_variances BEGIN
  SELECT RAISE(ABORT, 'Safe count history is immutable');
END;
CREATE TRIGGER IF NOT EXISTS safe_variances_no_delete
BEFORE DELETE ON safe_variances BEGIN
  SELECT RAISE(ABORT, 'Safe count history is immutable');
END;
CREATE TRIGGER IF NOT EXISTS safe_variance_resolutions_no_update
BEFORE UPDATE ON safe_variance_resolutions BEGIN
  SELECT RAISE(ABORT, 'Safe variance decisions are immutable');
END;
CREATE TRIGGER IF NOT EXISTS safe_variance_resolutions_no_delete
BEFORE DELETE ON safe_variance_resolutions BEGIN
  SELECT RAISE(ABORT, 'Safe variance decisions are immutable');
END;
