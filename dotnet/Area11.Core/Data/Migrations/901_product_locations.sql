-- Part 2: current product location lines can be replaced without deleting audit evidence.
-- Existing rows remain in physical_audit_locations with active=0; all current projections and
-- assignment guards use active=1 only. The original bin/batch uniqueness is retained: returning
-- to a previously used pair reactivates that stable row instead of deleting its history.
ALTER TABLE physical_audit_locations ADD COLUMN active INTEGER NOT NULL DEFAULT 1
    CHECK (active IN (0,1));
CREATE INDEX ix_physical_audit_locations_active_batch
    ON physical_audit_locations(active, batch_id);
CREATE INDEX ix_physical_audit_locations_active_bin
    ON physical_audit_locations(active, bin_id);

DROP TRIGGER trg_part1_assignment_before_insert;
DROP TRIGGER trg_part1_assignment_before_update;
DROP TRIGGER trg_part1_batch_stock_before_update;
DROP TRIGGER trg_part1_batch_active_before_update;

-- A zero-quantity evidence row is allowed on a historical negative batch. Positive assignments
-- still may not exceed the active batch's Total Stock or the active total across all bins.
CREATE TRIGGER trg_part1_assignment_before_insert
BEFORE INSERT ON physical_audit_locations
WHEN NEW.active=1 AND (
    NEW.assigned_qty_base < 0
    OR (NEW.assigned_qty_base > 0
        AND NEW.assigned_qty_base > COALESCE((SELECT qty_base FROM batches WHERE id=NEW.batch_id AND active=1), 0))
    OR (NEW.assigned_qty_base > 0
        AND (SELECT COALESCE(SUM(assigned_qty_base), 0) FROM physical_audit_locations
             WHERE batch_id=NEW.batch_id AND active=1) + NEW.assigned_qty_base
            > COALESCE((SELECT qty_base FROM batches WHERE id=NEW.batch_id AND active=1), 0)))
BEGIN
    SELECT RAISE(ABORT, 'Assigned quantity cannot exceed active batch Total Stock.');
END;

CREATE TRIGGER trg_part1_assignment_before_update
BEFORE UPDATE OF assigned_qty_base, batch_id, bin_id, active ON physical_audit_locations
WHEN NEW.active=1 AND (
    NEW.assigned_qty_base < 0
    OR (NEW.assigned_qty_base > 0
        AND NEW.assigned_qty_base > COALESCE((SELECT qty_base FROM batches WHERE id=NEW.batch_id AND active=1), 0))
    OR (NEW.assigned_qty_base > 0
        AND (SELECT COALESCE(SUM(assigned_qty_base), 0) FROM physical_audit_locations
             WHERE batch_id=NEW.batch_id AND active=1 AND id<>OLD.id) + NEW.assigned_qty_base
            > COALESCE((SELECT qty_base FROM batches WHERE id=NEW.batch_id AND active=1), 0)))
BEGIN
    SELECT RAISE(ABORT, 'Assigned quantity cannot exceed active batch Total Stock.');
END;

-- Inactive rows are evidence, not current assignments, and must not block a legacy stock correction.
-- Do not turn this into a global negative-stock rule: D-93 preserves historical negative batches.
CREATE TRIGGER trg_part1_batch_stock_before_update
BEFORE UPDATE OF qty_base ON batches
WHEN NEW.qty_base <> OLD.qty_base
 AND NEW.qty_base < (SELECT COALESCE(SUM(assigned_qty_base), 0)
                     FROM physical_audit_locations WHERE batch_id=OLD.id AND active=1)
 AND (SELECT COALESCE(SUM(assigned_qty_base), 0)
      FROM physical_audit_locations WHERE batch_id=OLD.id AND active=1) > 0
BEGIN
    SELECT RAISE(ABORT, 'Batch stock cannot be reduced below Assigned quantity.');
END;

CREATE TRIGGER trg_part1_batch_active_before_update
BEFORE UPDATE OF active ON batches
WHEN NEW.active=0 AND EXISTS (SELECT 1 FROM physical_audit_locations
                              WHERE batch_id=OLD.id AND assigned_qty_base>0 AND active=1)
BEGIN
    SELECT RAISE(ABORT, 'Batch stock cannot be reduced below Assigned quantity.');
END;
