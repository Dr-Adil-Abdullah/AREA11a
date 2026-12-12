-- Explicit return-to-khata offsets and cash-shift provenance for new financial rows.
-- Existing rows remain readable: every new reference is nullable where legacy data has no proof.

ALTER TABLE sales ADD COLUMN shift_id INTEGER REFERENCES shifts(id);
ALTER TABLE payments ADD COLUMN shift_id INTEGER REFERENCES shifts(id);
ALTER TABLE sale_returns ADD COLUMN shift_id INTEGER REFERENCES shifts(id);
ALTER TABLE sale_returns ADD COLUMN unsettled_paisa INTEGER NOT NULL DEFAULT 0;
ALTER TABLE sale_returns ADD COLUMN product_refund_paisa INTEGER NOT NULL DEFAULT 0;
ALTER TABLE provisional_returns ADD COLUMN shift_id INTEGER REFERENCES shifts(id);
ALTER TABLE provisional_returns ADD COLUMN customer_id INTEGER REFERENCES customers(id);
ALTER TABLE provisional_returns ADD COLUMN phone_key TEXT;
ALTER TABLE supplier_returns ADD COLUMN shift_id INTEGER REFERENCES shifts(id);
ALTER TABLE expenses ADD COLUMN shift_id INTEGER REFERENCES shifts(id);
ALTER TABLE owner_drawings ADD COLUMN shift_id INTEGER REFERENCES shifts(id);

-- These two new columns classify legacy refunds without changing their original totals or rows.
UPDATE sale_returns
SET unsettled_paisa = IFNULL(online_refund_paisa, 0)
WHERE lower(IFNULL(refund_method, '')) = 'online'
  AND IFNULL(online_refund_paisa, 0) > 0
  AND NOT EXISTS (SELECT 1 FROM online_entries o WHERE o.return_id = sale_returns.id AND o.direction = 'out');
UPDATE sale_returns
SET product_refund_paisa = IFNULL(refund_paisa, 0)
WHERE lower(IFNULL(refund_method, '')) = 'product' AND IFNULL(refund_paisa, 0) > 0;

UPDATE provisional_returns
SET phone_key = replace(replace(replace(replace(replace(ifnull(phone, ''), '-', ''), ' ', ''), '+', ''), '(', ''), ')', '')
WHERE phone_key IS NULL;
CREATE INDEX IF NOT EXISTS idx_provisional_phone_key_date ON provisional_returns(phone_key, date);
CREATE INDEX IF NOT EXISTS idx_provisional_customer_date ON provisional_returns(customer_id, date);

CREATE TABLE IF NOT EXISTS customer_return_offsets (
  id              INTEGER PRIMARY KEY AUTOINCREMENT,
  operation_id    TEXT NOT NULL UNIQUE,
  return_id       INTEGER NOT NULL REFERENCES sale_returns(id),
  return_code     TEXT NOT NULL,
  sale_id         INTEGER NOT NULL REFERENCES sales(id),
  customer_id     INTEGER NOT NULL REFERENCES customers(id),
  amount_paisa    INTEGER NOT NULL CHECK (amount_paisa > 0),
  reason          TEXT NOT NULL CHECK (length(trim(reason)) >= 3),
  note            TEXT,
  user_id         INTEGER NOT NULL REFERENCES users(id),
  user_name       TEXT NOT NULL,
  created_at      TEXT NOT NULL
);
CREATE INDEX IF NOT EXISTS idx_customer_return_offsets_code ON customer_return_offsets(return_code, id);
CREATE INDEX IF NOT EXISTS idx_customer_return_offsets_customer ON customer_return_offsets(customer_id, created_at, id);

CREATE TRIGGER IF NOT EXISTS customer_return_offsets_no_update
BEFORE UPDATE ON customer_return_offsets BEGIN
  SELECT RAISE(ABORT, 'Customer return offsets are immutable');
END;
CREATE TRIGGER IF NOT EXISTS customer_return_offsets_no_delete
BEFORE DELETE ON customer_return_offsets BEGIN
  SELECT RAISE(ABORT, 'Customer return offsets are immutable');
END;
