-- Part 5: transactional bin allocation, append-only allocation evidence, and open-audit movements.
-- This file deliberately runs before reserved 900/901 on a fresh ordinal migration. It references
-- only tables/columns that already exist in 001/002/007/072/074; it does not reference the
-- assigned_qty_base/active columns added by 900/901. Existing shops with those files recorded
-- skip them and simply apply this additive file after their existing schema.

ALTER TABLE physical_audit_bins ADD COLUMN active INTEGER NOT NULL DEFAULT 1
    CHECK (active IN (0,1));

-- A run's book_qty_base is its immutable snapshot. expected_qty_base is the live expected value
-- while the run is open: snapshot - sales + purchases + customer returns - supplier returns.
-- Counted quantity is never updated by a sale, purchase, or return.
ALTER TABLE physical_audit_run_items ADD COLUMN expected_qty_base REAL;
UPDATE physical_audit_run_items
SET expected_qty_base = book_qty_base
WHERE expected_qty_base IS NULL;

-- Null bin_id means Unassigned. Null location_id is also used for an Unassigned movement because
-- there is no physical_audit_locations row for Unassigned. The allocation table is written for
-- every new transaction, whether or not an audit run is open.
CREATE TABLE transaction_stock_allocations (
    id                         INTEGER PRIMARY KEY AUTOINCREMENT,
    document_type              TEXT NOT NULL,
    document_id                INTEGER NOT NULL,
    document_line_id           INTEGER NOT NULL,
    document_code              TEXT NOT NULL DEFAULT '',
    product_id                 INTEGER NOT NULL REFERENCES products(id),
    batch_id                   INTEGER NOT NULL REFERENCES batches(id),
    location_id                INTEGER,
    bin_id                     INTEGER,
    direction                  TEXT NOT NULL CHECK (direction IN ('in','out')),
    qty_base                   REAL NOT NULL CHECK (qty_base > 0),
    allocation_source          TEXT NOT NULL,
    before_qty_base            REAL,
    after_qty_base             REAL,
    before_total_stock_base    REAL,
    after_total_stock_base     REAL,
    before_unassigned_base     REAL,
    after_unassigned_base      REAL,
    actor_id                   INTEGER NOT NULL REFERENCES users(id),
    actor_name                 TEXT NOT NULL,
    created_at                 TEXT NOT NULL,
    UNIQUE(document_type, document_id, document_line_id)
);
CREATE INDEX ix_part5_allocation_document
    ON transaction_stock_allocations(document_type, document_id, document_line_id);
CREATE INDEX ix_part5_allocation_batch
    ON transaction_stock_allocations(batch_id, created_at, id);
CREATE INDEX ix_part5_allocation_bin
    ON transaction_stock_allocations(bin_id, created_at, id);

-- Every sale/purchase/customer-return/supplier-return line carries the actual selected bin. Null
-- is Unassigned or an unknown legacy location; the allocation row records which case it was.
ALTER TABLE sale_items ADD COLUMN bin_id INTEGER REFERENCES physical_audit_bins(id);
ALTER TABLE purchase_items ADD COLUMN bin_id INTEGER REFERENCES physical_audit_bins(id);
ALTER TABLE supplier_return_items ADD COLUMN bin_id INTEGER REFERENCES physical_audit_bins(id);
ALTER TABLE sale_returns ADD COLUMN bin_id INTEGER REFERENCES physical_audit_bins(id);
ALTER TABLE held_cart_items ADD COLUMN bin_id INTEGER REFERENCES physical_audit_bins(id);
CREATE INDEX ix_part5_sale_item_bin ON sale_items(bin_id, batch_id);
CREATE INDEX ix_part5_purchase_item_bin ON purchase_items(bin_id, batch_id);
CREATE INDEX ix_part5_supplier_return_item_bin ON supplier_return_items(bin_id, batch_id);
CREATE INDEX ix_part5_sale_return_bin ON sale_returns(bin_id, batch_id);

-- Open-audit evidence is separate from the immutable run snapshot and from counted_qty_base.
-- qty_base is the signed expected-quantity delta, not necessarily the stock-movement sign for a
-- quarantine workflow. after_count=1 means the bin had already been counted when this posted.
CREATE TABLE physical_audit_movements (
    id                         INTEGER PRIMARY KEY AUTOINCREMENT,
    run_id                     INTEGER NOT NULL REFERENCES physical_audit_runs(id),
    location_id                INTEGER,
    bin_id                     INTEGER,
    cabinet_id                 INTEGER,
    product_id                 INTEGER NOT NULL REFERENCES products(id),
    batch_id                   INTEGER NOT NULL REFERENCES batches(id),
    document_type              TEXT NOT NULL,
    document_id                INTEGER NOT NULL,
    document_line_id           INTEGER NOT NULL,
    document_code              TEXT NOT NULL DEFAULT '',
    movement_type              TEXT NOT NULL,
    qty_base                   REAL NOT NULL,
    allocation_source          TEXT NOT NULL,
    before_expected_qty_base   REAL,
    after_expected_qty_base    REAL,
    counted_qty_base           REAL,
    after_count                INTEGER NOT NULL DEFAULT 0 CHECK (after_count IN (0,1)),
    actor_id                   INTEGER NOT NULL REFERENCES users(id),
    actor_name                 TEXT NOT NULL,
    created_at                 TEXT NOT NULL
);
CREATE INDEX ix_part5_audit_movement_run
    ON physical_audit_movements(run_id, id);
CREATE INDEX ix_part5_audit_movement_location
    ON physical_audit_movements(run_id, location_id, id);
CREATE INDEX ix_part5_audit_movement_document
    ON physical_audit_movements(document_type, document_id, document_line_id);

-- Unassigned has no physical_audit_locations row. Keep its opening expectation separately so an
-- outgoing sale from Unassigned is visible in the same audit report instead of vanishing.
CREATE TABLE physical_audit_run_unassigned (
    run_id                 INTEGER NOT NULL REFERENCES physical_audit_runs(id) ON DELETE CASCADE,
    batch_id               INTEGER NOT NULL REFERENCES batches(id),
    product_id             INTEGER NOT NULL REFERENCES products(id),
    product_name           TEXT NOT NULL,
    batch_no               TEXT NOT NULL,
    snapshot_qty_base      REAL NOT NULL,
    expected_qty_base      REAL NOT NULL,
    counted_qty_base       REAL,
    counted_at             TEXT,
    counted_by             INTEGER REFERENCES users(id),
    PRIMARY KEY(run_id, batch_id)
);
CREATE INDEX ix_part5_unassigned_batch
    ON physical_audit_run_unassigned(batch_id, run_id);

-- An already-open run at upgrade time has no Part 5 movement history. MigrationRunner performs a
-- narrow baseline repair after 075/900/901, only when assigned_qty_base and active both exist.
-- That avoids guessing with book_qty_base on a fresh install (075 runs before reserved 900/901)
-- and avoids overwriting an open run's immutable book snapshot or any counted value.

-- Both evidence tables are append-only. A later correction must be a new document/allocation,
-- never an edit that rewrites what the counter or audit saw.
CREATE TRIGGER trg_part5_allocation_no_update
BEFORE UPDATE ON transaction_stock_allocations
BEGIN
    SELECT RAISE(ABORT, 'Transaction stock allocation evidence is immutable.');
END;
CREATE TRIGGER trg_part5_allocation_no_delete
BEFORE DELETE ON transaction_stock_allocations
BEGIN
    SELECT RAISE(ABORT, 'Transaction stock allocation evidence is immutable.');
END;
CREATE TRIGGER trg_part5_audit_movement_no_update
BEFORE UPDATE ON physical_audit_movements
BEGIN
    SELECT RAISE(ABORT, 'Physical audit movement evidence is immutable.');
END;
CREATE TRIGGER trg_part5_audit_movement_no_delete
BEFORE DELETE ON physical_audit_movements
BEGIN
    SELECT RAISE(ABORT, 'Physical audit movement evidence is immutable.');
END;
