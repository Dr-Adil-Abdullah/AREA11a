-- ============== PLACES: a small, shared list of the towns and areas (owner 2026-12-03, point D) ==============
-- The owner's words: "the place should be chosen from a list instead of typed freely, and a new place
-- must be addable on the spot; a customer's area is not the same thing as a supplier's city."
--
-- One table, one row per name, and a `type` column that says which list it belongs to:
--   'customer' - the mohalla / area a customer lives in (Gujranwala's Satellite Town, Model Town...)
--   'supplier' - the city a supplier delivers from (Sargodha, Faisalabad, Lahore, Kot Momin...)
--   'any'      - a name offered to both lists
--
-- Why one table and not two: the owner asked for "پرانا نام منتخب" - picking a name that already
-- exists instead of retyping it - and that is exactly a lookup by name. Two tables would let "Lahore"
-- exist twice with two different ids, which is the split this is meant to prevent.
--
-- Nothing is ever deleted: a place that stops being used is deactivated (the same rule every other
-- list in this shop follows, D-00b). Existing records are NOT rewritten - a customer saved before
-- today has no place, and that is shown as "not set", never as a guessed area.
CREATE TABLE IF NOT EXISTS places (
    id         INTEGER PRIMARY KEY AUTOINCREMENT,
    name       TEXT    NOT NULL,
    type       TEXT    NOT NULL DEFAULT 'any',   -- customer | supplier | any
    active     INTEGER NOT NULL DEFAULT 1,
    created_at TEXT    NOT NULL DEFAULT (datetime('now','localtime'))
);

-- One live name per list. A deactivated name may be added again (it is reactivated instead of
-- duplicated), which is why the index is partial: SQLite treats a partial unique index as covering
-- only the rows that match, so 'Lahore' can exist once as supplier and once as customer.
CREATE UNIQUE INDEX IF NOT EXISTS idx_places_name_type
    ON places(name COLLATE NOCASE, type) WHERE active = 1;

CREATE INDEX IF NOT EXISTS idx_places_type ON places(type, active, name COLLATE NOCASE);

-- ============== CUSTOMERS: where they live, and a free note (owner 2026-12-03, point D) ==============
-- `place_id` is a real reference, not a copied string: renaming a place fixes every customer at once,
-- and a customer can never point at a place that was deleted (it is deactivated, not deleted).
-- NULL means "not set" - which is the honest value for every customer saved before today.
ALTER TABLE customers ADD COLUMN place_id INTEGER REFERENCES places(id);

-- `notes` already exists on customers (001_core.sql) and is reused - no second note column.
CREATE INDEX IF NOT EXISTS idx_customers_place ON customers(place_id);
