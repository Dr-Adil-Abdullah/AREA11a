-- Part 4: bin-to-bin Transfer and owner-only recount Adjustment.
-- The table uses only identities that already exist in 072/001. Thus a fresh install can apply
-- this ordinary 074 migration before reserved 900/901, while an existing shop with those later
-- checkpoints already recorded applies this pending file after them. No active/assigned column is
-- referenced here. Transfer does not create a stock ledger row: it moves existing assigned quantity between bins,
-- so batches.qty_base (Total Stock) and Unassigned remain unchanged. Adjustment is the only Part 4
-- operation that changes batches.qty_base, and it writes its own movement/adjustment evidence.

CREATE TABLE physical_audit_adjustments (
    id                       INTEGER PRIMARY KEY AUTOINCREMENT,
    bin_id                   INTEGER NOT NULL REFERENCES physical_audit_bins(id),
    cabinet_id               INTEGER NOT NULL REFERENCES physical_audit_cabinets(id),
    batch_id                 INTEGER NOT NULL REFERENCES batches(id),
    product_id               INTEGER NOT NULL REFERENCES products(id),
    actor_id                 INTEGER NOT NULL REFERENCES users(id),
    actor_name               TEXT NOT NULL,
    reason                   TEXT NOT NULL,
    document_reference       TEXT NOT NULL DEFAULT '',
    old_quantity_base        REAL NOT NULL CHECK (old_quantity_base >= 0),
    new_quantity_base        REAL NOT NULL CHECK (new_quantity_base >= 0),
    difference_qty_base      REAL NOT NULL,
    previous_counted_qty_base REAL,
    recounted_qty_base       REAL NOT NULL CHECK (recounted_qty_base >= 0),
    old_total_stock_base     REAL NOT NULL,
    new_total_stock_base     REAL NOT NULL,
    movement_id              INTEGER NOT NULL REFERENCES stock_movements(id),
    changed_at               TEXT NOT NULL,
    CHECK (ABS(difference_qty_base - (new_quantity_base - old_quantity_base)) <= 0.0005),
    CHECK (new_total_stock_base >= 0)
);

-- The same old/new recount on the same bin and batch is one operation, not a repeatable stock edit.
-- The service also checks ExpectedOldQuantityBase, so a stale popup cannot apply it after another
-- transfer, recount adjustment, sale, or receipt changed the bin quantity.
CREATE UNIQUE INDEX ux_physical_audit_adjustment_difference
    ON physical_audit_adjustments(bin_id, batch_id, old_quantity_base, new_quantity_base);
CREATE INDEX ix_physical_audit_adjustments_bin
    ON physical_audit_adjustments(bin_id, changed_at, id);
CREATE INDEX ix_physical_audit_adjustments_batch
    ON physical_audit_adjustments(batch_id, changed_at, id);

-- Adjustment evidence is append-only, just like location history. Corrections require a new,
-- independently reasoned adjustment rather than rewriting the old count or its stock movement.
CREATE TRIGGER trg_part4_adjustment_no_update
BEFORE UPDATE ON physical_audit_adjustments
BEGIN
    SELECT RAISE(ABORT, 'Physical audit adjustment evidence is immutable.');
END;
CREATE TRIGGER trg_part4_adjustment_no_delete
BEFORE DELETE ON physical_audit_adjustments
BEGIN
    SELECT RAISE(ABORT, 'Physical audit adjustment evidence is immutable.');
END;
