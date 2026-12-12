-- Customer contact additions and stable place identities for partner catalog transfers.
-- Existing customer contact fields deliberately remain NULL; do not derive them from notes,
-- supplier addresses, or a customer's current place.
ALTER TABLE customers ADD COLUMN phone2 TEXT;
ALTER TABLE customers ADD COLUMN address TEXT;

-- Place External IDs are technical cross-workbook keys, not names. The active supplier starter
-- cities from migration 046 need the same opaque key in every shop; otherwise a normal CSV export
-- would conflict with the receiving shop's own starter row. Match both kind and active state so a
-- customer-area with the same spelling is never mistaken for a supplier city. These fixed keys are
-- not derived from place names. Other existing places receive random opaque keys.
ALTER TABLE places ADD COLUMN external_id TEXT;
UPDATE places SET external_id = '8b964a2e-775b-45d0-9a91-3dfce4f00001'
WHERE id = (SELECT id FROM places WHERE name = 'Gujranwala' COLLATE NOCASE AND type = 'supplier' AND IFNULL(active, 1) = 1 ORDER BY id LIMIT 1)
  AND (external_id IS NULL OR trim(external_id) = '');
UPDATE places SET external_id = '8b964a2e-775b-45d0-9a91-3dfce4f00002'
WHERE id = (SELECT id FROM places WHERE name = 'Sargodha' COLLATE NOCASE AND type = 'supplier' AND IFNULL(active, 1) = 1 ORDER BY id LIMIT 1)
  AND (external_id IS NULL OR trim(external_id) = '');
UPDATE places SET external_id = '8b964a2e-775b-45d0-9a91-3dfce4f00003'
WHERE id = (SELECT id FROM places WHERE name = 'Faisalabad' COLLATE NOCASE AND type = 'supplier' AND IFNULL(active, 1) = 1 ORDER BY id LIMIT 1)
  AND (external_id IS NULL OR trim(external_id) = '');
UPDATE places SET external_id = '8b964a2e-775b-45d0-9a91-3dfce4f00004'
WHERE id = (SELECT id FROM places WHERE name = 'Lahore' COLLATE NOCASE AND type = 'supplier' AND IFNULL(active, 1) = 1 ORDER BY id LIMIT 1)
  AND (external_id IS NULL OR trim(external_id) = '');
UPDATE places SET external_id = '8b964a2e-775b-45d0-9a91-3dfce4f00005'
WHERE id = (SELECT id FROM places WHERE name = 'Kot Momin' COLLATE NOCASE AND type = 'supplier' AND IFNULL(active, 1) = 1 ORDER BY id LIMIT 1)
  AND (external_id IS NULL OR trim(external_id) = '');

UPDATE places
SET external_id = lower(hex(randomblob(16)))
WHERE external_id IS NULL OR trim(external_id) = '';

CREATE UNIQUE INDEX IF NOT EXISTS idx_places_external_id
    ON places(external_id COLLATE NOCASE)
    WHERE external_id IS NOT NULL AND trim(external_id) <> '';
