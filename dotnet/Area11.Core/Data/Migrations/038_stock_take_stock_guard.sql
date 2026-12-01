-- D-120/A: stock-take may correct only stock unchanged since its frozen snapshot.
-- Domain stock-change evidence, NOT a run/request identity, retry token, or business lock.
-- Retain revision rows after deletion to detect delete/reinsert and quantity A -> B -> A.
CREATE TABLE stock_take_stock_revisions (
    batch_id INTEGER PRIMARY KEY,
    revision INTEGER NOT NULL CHECK(revision >= 0)
);
INSERT INTO stock_take_stock_revisions(batch_id, revision) SELECT id, 0 FROM batches;

-- Product-level evidence protects found rows, including insert -> delete returning to no batches.
CREATE TABLE stock_take_product_revisions (
    product_id INTEGER PRIMARY KEY,
    revision INTEGER NOT NULL CHECK(revision >= 0)
);
INSERT INTO stock_take_product_revisions(product_id, revision) SELECT id, 0 FROM products;
CREATE TRIGGER stock_take_product_revision_insert AFTER INSERT ON products
BEGIN
    INSERT INTO stock_take_product_revisions(product_id, revision) VALUES(NEW.id, 0)
    ON CONFLICT(product_id) DO UPDATE SET revision = revision + 1;
END;

CREATE TRIGGER stock_take_revision_insert AFTER INSERT ON batches
BEGIN
    INSERT INTO stock_take_stock_revisions(batch_id, revision) VALUES(NEW.id, 0)
    ON CONFLICT(batch_id) DO UPDATE SET revision = revision + 1;
    INSERT INTO stock_take_product_revisions(product_id, revision) VALUES(NEW.product_id, 1)
    ON CONFLICT(product_id) DO UPDATE SET revision = revision + 1;
END;

CREATE TRIGGER stock_take_revision_update AFTER UPDATE OF qty_base, product_id, active ON batches
WHEN NEW.qty_base IS NOT OLD.qty_base OR NEW.product_id IS NOT OLD.product_id OR NEW.active IS NOT OLD.active
BEGIN
    INSERT INTO stock_take_stock_revisions(batch_id, revision) VALUES(NEW.id, 1)
    ON CONFLICT(batch_id) DO UPDATE SET revision = revision + 1;
    INSERT INTO stock_take_product_revisions(product_id, revision) VALUES(OLD.product_id, 1)
    ON CONFLICT(product_id) DO UPDATE SET revision = revision + 1;
    INSERT INTO stock_take_product_revisions(product_id, revision)
    SELECT NEW.product_id, 1 WHERE NEW.product_id IS NOT OLD.product_id
    ON CONFLICT(product_id) DO UPDATE SET revision = revision + 1;
END;

CREATE TRIGGER stock_take_revision_delete AFTER DELETE ON batches
BEGIN
    INSERT INTO stock_take_stock_revisions(batch_id, revision) VALUES(OLD.id, 1)
    ON CONFLICT(batch_id) DO UPDATE SET revision = revision + 1;
    INSERT INTO stock_take_product_revisions(product_id, revision) VALUES(OLD.product_id, 1)
    ON CONFLICT(product_id) DO UPDATE SET revision = revision + 1;
END;

-- No invented baseline for already-open pre-upgrade sheets. They must be cancelled/recounted.
ALTER TABLE stock_take_items ADD COLUMN stock_guard TEXT;
