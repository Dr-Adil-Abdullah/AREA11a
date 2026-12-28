-- Audit layout popup: display order is separate from stable numeric coordinates and bin IDs.
-- Existing rows/columns keep their current numeric-coordinate order through a one-time backfill.
-- This is an ordinary additive migration; 900/901 remain the reserved Part 1/Part 2 checkpoints.
ALTER TABLE physical_audit_rows ADD COLUMN sort_order INTEGER NOT NULL DEFAULT 0;
ALTER TABLE physical_audit_columns ADD COLUMN sort_order INTEGER NOT NULL DEFAULT 0;
UPDATE physical_audit_rows SET sort_order=row_number;
UPDATE physical_audit_columns SET sort_order=column_number;
CREATE INDEX IF NOT EXISTS ix_physical_audit_rows_layout
    ON physical_audit_rows(cabinet_id, active, sort_order, id);
CREATE INDEX IF NOT EXISTS ix_physical_audit_columns_layout
    ON physical_audit_columns(cabinet_id, active, sort_order, id);
