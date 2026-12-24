-- Purchase C: keep the supplier bill's discount and any overpayment visible without changing
-- the established supplier ledger (total charged minus the full payment).
ALTER TABLE purchases ADD COLUMN advance_paisa INTEGER NOT NULL DEFAULT 0;
ALTER TABLE purchase_items ADD COLUMN discount_paisa INTEGER NOT NULL DEFAULT 0;

-- A trigger, rather than a unique index, also upgrades old files that already contain duplicate
-- paper bill numbers without deleting or rewriting those historical rows. New writes and updates
-- are refused at the database boundary; NULL, empty and whitespace-only numbers remain allowed.
CREATE INDEX IF NOT EXISTS idx_purchases_supplier_bill
ON purchases(supplier_id, supplier_invoice_no);

CREATE TRIGGER IF NOT EXISTS trg_purchases_supplier_bill_insert
BEFORE INSERT ON purchases
WHEN NEW.supplier_id IS NOT NULL
 AND NEW.supplier_invoice_no IS NOT NULL
 AND TRIM(NEW.supplier_invoice_no, ' ' || char(9) || char(10) || char(13)) <> ''
 AND EXISTS (
     SELECT 1 FROM purchases p
     WHERE p.supplier_id = NEW.supplier_id
       AND p.supplier_invoice_no IS NOT NULL
       AND TRIM(p.supplier_invoice_no, ' ' || char(9) || char(10) || char(13)) <> ''
       AND TRIM(p.supplier_invoice_no, ' ' || char(9) || char(10) || char(13)) = TRIM(NEW.supplier_invoice_no, ' ' || char(9) || char(10) || char(13))
 )
BEGIN
    SELECT RAISE(ABORT, 'Duplicate supplier bill number for this supplier');
END;

CREATE TRIGGER IF NOT EXISTS trg_purchases_supplier_bill_update
BEFORE UPDATE OF supplier_id, supplier_invoice_no ON purchases
WHEN NEW.supplier_id IS NOT NULL
 AND NEW.supplier_invoice_no IS NOT NULL
 AND TRIM(NEW.supplier_invoice_no, ' ' || char(9) || char(10) || char(13)) <> ''
 AND EXISTS (
     SELECT 1 FROM purchases p
     WHERE p.id <> OLD.id
       AND p.supplier_id = NEW.supplier_id
       AND p.supplier_invoice_no IS NOT NULL
       AND TRIM(p.supplier_invoice_no, ' ' || char(9) || char(10) || char(13)) <> ''
       AND TRIM(p.supplier_invoice_no, ' ' || char(9) || char(10) || char(13)) = TRIM(NEW.supplier_invoice_no, ' ' || char(9) || char(10) || char(13))
 )
BEGIN
    SELECT RAISE(ABORT, 'Duplicate supplier bill number for this supplier');
END;
