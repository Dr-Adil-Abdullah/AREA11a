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

-- `credit_limit_paisa`: 0 = no new credit, the same hard ceiling it has on a customer. A supplier's limit is
-- the owner's own ceiling on how far the shop lets one company's payable grow; it WARNS at the
-- purchase page and is never a reason to refuse a delivery (see CreditLimitWords).
ALTER TABLE suppliers ADD COLUMN credit_limit_paisa INTEGER NOT NULL DEFAULT 0;

CREATE INDEX IF NOT EXISTS idx_suppliers_place ON suppliers(place_id);

-- WHY THERE IS NO UNIQUE INDEX ON THE NAME (learned the hard way, CI 47185837754):
-- I added one, and the whole test suite went red inside TestData.AddSupplier - a fixture that adds
-- several suppliers under the default name to one shop. Real shops are allowed to do the same: the
-- same company is sometimes written twice on purpose ("GSK Depot" and "GSK Depot" with two phone
-- numbers, or a second depot of one agency), and the owner's own CSV import may bring a second row.
-- A unique constraint would therefore have REFUSED data the shop already legitimately has, and an
-- existing database with two such rows could not even be opened - the migration would fail on the
-- owner's real file. So the rule stays where the owner asked for it: the CREATE form and the
-- correction form warn and refuse a duplicate NAME AT THAT MOMENT (PartnerService), and nothing in
-- the schema forbids what is already there.
