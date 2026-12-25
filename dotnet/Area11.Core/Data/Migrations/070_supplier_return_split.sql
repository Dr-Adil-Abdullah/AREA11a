-- C3 supplier-return settlement parts. Legacy settled=1 remains a full cash return and
-- settled=0 remains a full credit note; the explicit split columns describe new rows only.
ALTER TABLE supplier_returns ADD COLUMN refund_method TEXT NOT NULL DEFAULT '';
ALTER TABLE supplier_returns ADD COLUMN cash_refund_paisa INTEGER NOT NULL DEFAULT 0;
ALTER TABLE supplier_returns ADD COLUMN online_refund_paisa INTEGER NOT NULL DEFAULT 0;
ALTER TABLE supplier_returns ADD COLUMN credit_reduced_paisa INTEGER NOT NULL DEFAULT 0;
ALTER TABLE supplier_returns ADD COLUMN product_refund_paisa INTEGER NOT NULL DEFAULT 0;
ALTER TABLE supplier_returns ADD COLUMN refund_tag TEXT;

-- An online supplier refund is money ARRIVING in the shop's wallet, not a sale-return FK.
ALTER TABLE online_entries ADD COLUMN supplier_return_id INTEGER REFERENCES supplier_returns(id);

UPDATE supplier_returns
SET refund_method = CASE WHEN settled = 1 THEN 'cash' ELSE 'credit' END,
    cash_refund_paisa = CASE WHEN settled = 1 THEN total_paisa ELSE 0 END,
    credit_reduced_paisa = CASE WHEN settled = 0 THEN total_paisa ELSE 0 END;

CREATE INDEX IF NOT EXISTS idx_supplier_returns_split ON supplier_returns(supplier_id, date, refund_method);
CREATE INDEX IF NOT EXISTS idx_online_supplier_return ON online_entries(supplier_return_id, direction);
