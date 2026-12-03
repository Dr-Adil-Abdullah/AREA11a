-- ============== SUPPLIERS: place, credit limit (owner 2026-12-03, point E) ==============
-- The owner's words for a new supplier: name, phone, agency, place, photos, note, limit - and every
-- one of them editable afterwards. Supplier creation already had name/phone/agency/notes/photo; what
-- was missing is a place (chosen from the same list customers use, but the supplier list), a credit
-- limit, and ANY way to correct the record once it was saved (PartnerService had no UpdateSupplier).
--
-- `place_id` points at the shared `places` table (migration 044) with type 'supplier': the owner's
-- rule that a supplier's city is NOT a customer's area is kept by the dropdown query, not by a
-- second table. NULL means "not set" - the honest value for every supplier saved before today.
ALTER TABLE suppliers ADD COLUMN place_id INTEGER REFERENCES places(id);

-- `credit_limit_paisa`: 0 = no limit, the same meaning it has on a customer. A supplier's limit is
-- the owner's own ceiling on how far the shop lets one company's payable grow; it WARNS at the
-- purchase page and is never a reason to refuse a delivery (see CreditLimitWords).
ALTER TABLE suppliers ADD COLUMN credit_limit_paisa INTEGER NOT NULL DEFAULT 0;

CREATE INDEX IF NOT EXISTS idx_suppliers_place ON suppliers(place_id);

-- The same name written twice is how one company's payables get split in two, so the list refuses a
-- second live supplier with the same name (case-insensitive). It is an index and not a constraint on
-- the column, so it can be added to an existing shop: the migration fails loudly if the shop ALREADY
-- has two suppliers with one name, instead of silently merging money that belongs to two people.
CREATE UNIQUE INDEX IF NOT EXISTS idx_suppliers_live_name
    ON suppliers(name COLLATE NOCASE) WHERE active = 1;
