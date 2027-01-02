-- Compatibility for databases that applied the local 073/074 location lineage before
-- the remote 4952 location checkpoints. Remote migration files are deliberately unchanged.
--
-- The local lineage alone used stock_batch_locations as a legacy allocation table. The remote
-- lineage uses physical_audit_locations directly. Keep only that unique legacy table here; do
-- not recreate remote columns, indexes, history tables, or triggers in this SQL file.
-- MigrationRunner performs the narrow local-lineage backfill and missing safety-trigger repair
-- after this file, only when the local 074 ledger entry and its complete schema are present.
-- Existing physical_audit_locations rows and assigned quantities are never overwritten.
CREATE TABLE IF NOT EXISTS stock_batch_locations (
  id          INTEGER PRIMARY KEY AUTOINCREMENT,
  batch_id    INTEGER NOT NULL REFERENCES batches(id) ON DELETE CASCADE,
  bin_id      INTEGER NOT NULL REFERENCES physical_audit_bins(id) ON DELETE CASCADE,
  qty_base    REAL NOT NULL CHECK(qty_base >= 0),
  note        TEXT,
  created_at  TEXT NOT NULL DEFAULT (datetime('now','localtime')),
  updated_at  TEXT NOT NULL DEFAULT (datetime('now','localtime')),
  UNIQUE(batch_id, bin_id)
);
CREATE INDEX IF NOT EXISTS idx_stock_batch_locations_batch ON stock_batch_locations(batch_id);
CREATE INDEX IF NOT EXISTS idx_stock_batch_locations_bin ON stock_batch_locations(bin_id);
