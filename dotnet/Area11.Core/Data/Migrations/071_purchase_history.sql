-- Purchase Bills is a read-only history of the delivery that was posted.
-- Keep the original payment plan on the purchase itself. Older rows stay NULL on purpose:
-- a payment row can prove a cash/online part, but it cannot prove whether an old bill was
-- direct, split, or a zero-paid cash/online entry. The history screen says "not recorded"
-- instead of inventing a method for those rows.
ALTER TABLE purchases ADD COLUMN payment_method TEXT;

CREATE INDEX IF NOT EXISTS idx_purchases_created_at ON purchases(created_at);
