-- Part 1 only: durable location identity, owner names and current assigned quantities.
-- Existing audit book/count/run snapshots are retained. No shop data is cleaned or deleted here.
-- A dimension name is optional; NULL means its existing numeric name. Names are scoped to one
-- cabinet and compared case-insensitively. The same name may be reused in another cabinet.
ALTER TABLE physical_audit_rows ADD COLUMN custom_name TEXT;
ALTER TABLE physical_audit_columns ADD COLUMN custom_name TEXT;
ALTER TABLE physical_audit_bins ADD COLUMN custom_name TEXT;

-- Current assignment is separate from the audit book quantity and all run snapshots.
-- Existing current-book quantities are carried into the new current field; book_qty_base is not changed.
ALTER TABLE physical_audit_locations ADD COLUMN assigned_qty_base REAL NOT NULL DEFAULT 0
    CHECK (assigned_qty_base >= 0);
UPDATE physical_audit_locations SET assigned_qty_base = book_qty_base;

CREATE UNIQUE INDEX ux_physical_audit_rows_custom_name
    ON physical_audit_rows(cabinet_id, custom_name COLLATE NOCASE)
    WHERE custom_name IS NOT NULL;
CREATE UNIQUE INDEX ux_physical_audit_columns_custom_name
    ON physical_audit_columns(cabinet_id, custom_name COLLATE NOCASE)
    WHERE custom_name IS NOT NULL;
CREATE UNIQUE INDEX ux_physical_audit_bins_custom_name
    ON physical_audit_bins(cabinet_id, custom_name COLLATE NOCASE)
    WHERE custom_name IS NOT NULL;

-- Snapshot labels are denormalized evidence. Backfill the exact legacy display text; future runs
-- can store a custom label without allowing a later rename to rewrite what the owner saw.
ALTER TABLE physical_audit_run_bins ADD COLUMN location_label TEXT;
ALTER TABLE physical_audit_run_bins ADD COLUMN full_label TEXT;
ALTER TABLE physical_audit_run_items ADD COLUMN location_label TEXT;
ALTER TABLE physical_audit_run_items ADD COLUMN full_label TEXT;
UPDATE physical_audit_run_bins
SET location_label = 'Column ' || column_number || ', Row ' || row_number,
    full_label = cabinet_name || ' > Column ' || column_number || ', Row ' || row_number;
UPDATE physical_audit_run_items
SET location_label = 'Column ' || column_number || ', Row ' || row_number,
    full_label = cabinet_name || ' > Column ' || column_number || ', Row ' || row_number;

-- Append-only location evidence. A rename records the stable bin id and both complete labels;
-- quantity events can additionally identify product/batch/source/destination/document later.
CREATE TABLE physical_audit_location_history (
    id INTEGER PRIMARY KEY AUTOINCREMENT,
    bin_id INTEGER NOT NULL REFERENCES physical_audit_bins(id),
    cabinet_id INTEGER NOT NULL REFERENCES physical_audit_cabinets(id),
    operation TEXT NOT NULL,
    entity_type TEXT NOT NULL DEFAULT 'bin',
    entity_id INTEGER NOT NULL DEFAULT 0,
    row_number INTEGER NOT NULL,
    column_number INTEGER NOT NULL,
    old_row_number INTEGER NOT NULL,
    old_column_number INTEGER NOT NULL,
    old_custom_name TEXT,
    new_custom_name TEXT,
    old_label TEXT NOT NULL,
    new_label TEXT NOT NULL,
    old_full_label TEXT NOT NULL,
    new_full_label TEXT NOT NULL,
    product_id INTEGER,
    batch_id INTEGER,
    quantity_base REAL,
    source_bin_id INTEGER,
    destination_bin_id INTEGER,
    source_label TEXT,
    destination_label TEXT,
    actor_id INTEGER NOT NULL,
    actor_name TEXT NOT NULL,
    reason TEXT NOT NULL DEFAULT '',
    document_reference TEXT NOT NULL DEFAULT '',
    changed_at TEXT NOT NULL
);
CREATE INDEX ix_physical_audit_location_history_bin
    ON physical_audit_location_history(bin_id, id);
CREATE INDEX ix_physical_audit_location_history_cabinet
    ON physical_audit_location_history(cabinet_id, changed_at, id);

-- History is evidence, not an editable settings table.
CREATE TRIGGER trg_part1_location_history_no_update
BEFORE UPDATE ON physical_audit_location_history
BEGIN
    SELECT RAISE(ABORT, 'Physical audit location history is immutable.');
END;
CREATE TRIGGER trg_part1_location_history_no_delete
BEFORE DELETE ON physical_audit_location_history
BEGIN
    SELECT RAISE(ABORT, 'Physical audit location history is immutable.');
END;

-- Assignment is validated inside the database as well as in Core. The sum across all bins for a
-- batch prevents two individually valid rows from creating Assigned > Total Stock.
CREATE TRIGGER trg_part1_assignment_before_insert
BEFORE INSERT ON physical_audit_locations
WHEN NEW.assigned_qty_base < 0
  OR NEW.assigned_qty_base > COALESCE((SELECT qty_base FROM batches WHERE id=NEW.batch_id AND active=1), 0)
  OR (SELECT COALESCE(SUM(assigned_qty_base), 0) FROM physical_audit_locations
      WHERE batch_id=NEW.batch_id AND id<>NEW.id) + NEW.assigned_qty_base
     > COALESCE((SELECT qty_base FROM batches WHERE id=NEW.batch_id AND active=1), 0)
BEGIN
    SELECT RAISE(ABORT, 'Assigned quantity cannot exceed active batch Total Stock.');
END;

CREATE TRIGGER trg_part1_assignment_before_update
BEFORE UPDATE OF assigned_qty_base, batch_id ON physical_audit_locations
WHEN NEW.assigned_qty_base < 0
  OR NEW.assigned_qty_base > COALESCE((SELECT qty_base FROM batches WHERE id=NEW.batch_id AND active=1), 0)
  OR (SELECT COALESCE(SUM(assigned_qty_base), 0) FROM physical_audit_locations
      WHERE batch_id=NEW.batch_id AND id<>NEW.id) + NEW.assigned_qty_base
     > COALESCE((SELECT qty_base FROM batches WHERE id=NEW.batch_id AND active=1), 0)
BEGIN
    SELECT RAISE(ABORT, 'Assigned quantity cannot exceed active batch Total Stock.');
END;

-- A stock reduction may not make a positively assigned batch's Unassigned negative. Do not turn
-- this into a global negative-stock rule: D-93 preserves historical negative batches and their
-- audited reconciliation. Active-only changes must also remain possible for those old rows.
CREATE TRIGGER trg_part1_batch_stock_before_update
BEFORE UPDATE OF qty_base ON batches
WHEN NEW.qty_base <> OLD.qty_base
 AND NEW.qty_base < (SELECT COALESCE(SUM(assigned_qty_base), 0)
                     FROM physical_audit_locations WHERE batch_id=OLD.id)
 AND (SELECT COALESCE(SUM(assigned_qty_base), 0)
      FROM physical_audit_locations WHERE batch_id=OLD.id) > 0
BEGIN
    SELECT RAISE(ABORT, 'Batch stock cannot be reduced below Assigned quantity.');
END;

CREATE TRIGGER trg_part1_batch_active_before_update
BEFORE UPDATE OF active ON batches
WHEN NEW.active=0 AND EXISTS (SELECT 1 FROM physical_audit_locations
                              WHERE batch_id=OLD.id AND assigned_qty_base>0)
BEGIN
    SELECT RAISE(ABORT, 'Batch stock cannot be reduced below Assigned quantity.');
END;
