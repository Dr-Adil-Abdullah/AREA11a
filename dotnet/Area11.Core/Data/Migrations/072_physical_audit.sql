-- Physical shelf audit. This is additive: existing stock, stock-take and black-box rows are untouched.
-- Dimensions and bins are deactivated, never deleted, so a later layout change cannot erase a tick,
-- a date, a location count or the identity of a bin.
CREATE TABLE IF NOT EXISTS physical_audit_cabinets (
  id          INTEGER PRIMARY KEY AUTOINCREMENT,
  name        TEXT NOT NULL,
  sort_order  INTEGER NOT NULL DEFAULT 0,
  active      INTEGER NOT NULL DEFAULT 1,
  created_at  TEXT NOT NULL DEFAULT (datetime('now','localtime')),
  updated_at  TEXT NOT NULL DEFAULT (datetime('now','localtime'))
);

CREATE TABLE IF NOT EXISTS physical_audit_rows (
  id          INTEGER PRIMARY KEY AUTOINCREMENT,
  cabinet_id  INTEGER NOT NULL REFERENCES physical_audit_cabinets(id) ON DELETE CASCADE,
  row_number  INTEGER NOT NULL,
  active      INTEGER NOT NULL DEFAULT 1,
  UNIQUE(cabinet_id, row_number)
);

CREATE TABLE IF NOT EXISTS physical_audit_columns (
  id          INTEGER PRIMARY KEY AUTOINCREMENT,
  cabinet_id  INTEGER NOT NULL REFERENCES physical_audit_cabinets(id) ON DELETE CASCADE,
  column_number INTEGER NOT NULL,
  active      INTEGER NOT NULL DEFAULT 1,
  UNIQUE(cabinet_id, column_number)
);

CREATE TABLE IF NOT EXISTS physical_audit_bins (
  id          INTEGER PRIMARY KEY AUTOINCREMENT,
  cabinet_id  INTEGER NOT NULL REFERENCES physical_audit_cabinets(id) ON DELETE CASCADE,
  row_id      INTEGER NOT NULL REFERENCES physical_audit_rows(id),
  column_id   INTEGER NOT NULL REFERENCES physical_audit_columns(id),
  checked     INTEGER NOT NULL DEFAULT 0,
  checked_at  TEXT,
  checked_by  INTEGER REFERENCES users(id),
  note        TEXT,
  created_at  TEXT NOT NULL DEFAULT (datetime('now','localtime')),
  updated_at  TEXT NOT NULL DEFAULT (datetime('now','localtime')),
  UNIQUE(cabinet_id, row_id, column_id)
);
CREATE INDEX IF NOT EXISTS idx_physical_audit_bins_cabinet ON physical_audit_bins(cabinet_id);

-- The current location book is separate from the immutable run snapshots below. Book quantity is
-- frozen when a batch is assigned to a bin; counting here does not silently move stock.
CREATE TABLE IF NOT EXISTS physical_audit_locations (
  id               INTEGER PRIMARY KEY AUTOINCREMENT,
  bin_id           INTEGER NOT NULL REFERENCES physical_audit_bins(id) ON DELETE CASCADE,
  batch_id         INTEGER NOT NULL REFERENCES batches(id) ON DELETE CASCADE,
  book_qty_base    REAL NOT NULL DEFAULT 0,
  counted_qty_base REAL,
  counted_at       TEXT,
  counted_by       INTEGER REFERENCES users(id),
  note             TEXT,
  created_at       TEXT NOT NULL DEFAULT (datetime('now','localtime')),
  updated_at       TEXT NOT NULL DEFAULT (datetime('now','localtime')),
  UNIQUE(bin_id, batch_id)
);
CREATE INDEX IF NOT EXISTS idx_physical_audit_locations_batch ON physical_audit_locations(batch_id);

CREATE TABLE IF NOT EXISTS physical_audit_runs (
  id          INTEGER PRIMARY KEY AUTOINCREMENT,
  code        TEXT NOT NULL UNIQUE,
  run_date    TEXT NOT NULL,
  status      TEXT NOT NULL DEFAULT 'open',
  note        TEXT,
  created_by  INTEGER REFERENCES users(id),
  created_at  TEXT NOT NULL DEFAULT (datetime('now','localtime'))
);
CREATE INDEX IF NOT EXISTS idx_physical_audit_runs_date ON physical_audit_runs(run_date, id);

-- A run stores the bin tick and the denormalized product/batch/expiry evidence at that time.
-- No foreign key on the snapshot's bin/batch is intentional: later layout or catalogue changes
-- must not rewrite what the owner saw on the historical date.
CREATE TABLE IF NOT EXISTS physical_audit_run_bins (
  run_id        INTEGER NOT NULL REFERENCES physical_audit_runs(id) ON DELETE CASCADE,
  bin_id        INTEGER NOT NULL,
  cabinet_id    INTEGER NOT NULL,
  cabinet_name  TEXT NOT NULL,
  row_number    INTEGER NOT NULL,
  column_number INTEGER NOT NULL,
  checked       INTEGER NOT NULL DEFAULT 0,
  checked_at    TEXT,
  checked_by    INTEGER REFERENCES users(id),
  note          TEXT,
  PRIMARY KEY(run_id, bin_id)
);

CREATE TABLE IF NOT EXISTS physical_audit_run_items (
  id               INTEGER PRIMARY KEY AUTOINCREMENT,
  run_id           INTEGER NOT NULL REFERENCES physical_audit_runs(id) ON DELETE CASCADE,
  location_id      INTEGER NOT NULL,
  bin_id           INTEGER NOT NULL,
  batch_id         INTEGER NOT NULL,
  product_id       INTEGER NOT NULL,
  product_name     TEXT NOT NULL,
  batch_no         TEXT NOT NULL,
  expiry_date      TEXT,
  book_qty_base    REAL NOT NULL DEFAULT 0,
  counted_qty_base REAL,
  variance_qty_base REAL,
  counted_at       TEXT,
  counted_by       INTEGER REFERENCES users(id),
  note             TEXT,
  cabinet_id       INTEGER NOT NULL,
  cabinet_name     TEXT NOT NULL,
  row_number       INTEGER NOT NULL,
  column_number    INTEGER NOT NULL,
  UNIQUE(run_id, location_id)
);
CREATE INDEX IF NOT EXISTS idx_physical_audit_run_items_run ON physical_audit_run_items(run_id, bin_id);
CREATE INDEX IF NOT EXISTS idx_physical_audit_run_items_product ON physical_audit_run_items(product_id, batch_id, run_id);
