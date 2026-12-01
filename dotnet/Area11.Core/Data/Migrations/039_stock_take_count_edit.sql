-- Count edits, not stock revisions or durable operation identity. Old rows start at revision 0.
-- Every Count/Clear UPDATE advances even for equal values; same-second ABA must invalidate editors.
ALTER TABLE stock_take_items ADD COLUMN count_revision INTEGER NOT NULL DEFAULT 0;
CREATE TRIGGER stock_take_count_revision AFTER UPDATE OF
  counted_qty_base,unit_entered,qty_entered,diff_qty_base,value_paisa,counted_by,counted_at,note
ON stock_take_items
BEGIN
  UPDATE stock_take_items SET count_revision=count_revision+1 WHERE id=NEW.id;
END;

CREATE TABLE stock_take_pack_revisions (product_id INTEGER PRIMARY KEY, revision INTEGER NOT NULL);
INSERT INTO stock_take_pack_revisions(product_id,revision) SELECT id,0 FROM products;
CREATE TRIGGER stock_take_pack_insert AFTER INSERT ON products
BEGIN
  INSERT INTO stock_take_pack_revisions(product_id,revision) VALUES(NEW.id,1)
  ON CONFLICT(product_id) DO UPDATE SET revision=revision+1;
END;
CREATE TRIGGER stock_take_pack_update AFTER UPDATE OF box_strips,strip_tablets,base_unit,active ON products
WHEN NEW.box_strips IS NOT OLD.box_strips OR NEW.strip_tablets IS NOT OLD.strip_tablets
  OR NEW.base_unit IS NOT OLD.base_unit OR NEW.active IS NOT OLD.active
BEGIN
  INSERT INTO stock_take_pack_revisions(product_id,revision) VALUES(NEW.id,1)
  ON CONFLICT(product_id) DO UPDATE SET revision=revision+1;
END;
CREATE TRIGGER stock_take_pack_delete AFTER DELETE ON products
BEGIN
  INSERT INTO stock_take_pack_revisions(product_id,revision) VALUES(OLD.id,1)
  ON CONFLICT(product_id) DO UPDATE SET revision=revision+1;
END;

-- Conservative shared policy revision: a change to ANY unit's quantity semantics asks for review.
CREATE TABLE stock_take_unit_revision (id INTEGER PRIMARY KEY CHECK(id=1), revision INTEGER NOT NULL);
INSERT INTO stock_take_unit_revision(id,revision) VALUES(1,0);
CREATE TRIGGER stock_take_unit_insert AFTER INSERT ON units
BEGIN
  UPDATE stock_take_unit_revision SET revision=revision+1 WHERE id=1;
END;
CREATE TRIGGER stock_take_unit_update AFTER UPDATE OF name,active,whole_only ON units
WHEN NEW.name IS NOT OLD.name OR NEW.active IS NOT OLD.active OR NEW.whole_only IS NOT OLD.whole_only
BEGIN
  UPDATE stock_take_unit_revision SET revision=revision+1 WHERE id=1;
END;
CREATE TRIGGER stock_take_unit_delete AFTER DELETE ON units
BEGIN
  UPDATE stock_take_unit_revision SET revision=revision+1 WHERE id=1;
END;
