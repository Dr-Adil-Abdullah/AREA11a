-- ============== STARTER CITIES (owner 2026-12-03, point F) ==============
-- The owner named his own examples: «Sargodha, Faisalabad, Lahore, Kot Momin…». A dropdown that is
-- empty on a shop's first day makes the person type every city by hand - and typing is exactly what
-- point F was meant to end. So the four cities he named are written here once, plus the shop's own
-- town, which is the one city a Gujranwala shop is nearly always paying.
--
-- These are ordinary rows in `places`: the owner can put any of them away (the list refuses only a
-- name that records already use) or add fifty more beside them. Nothing here is special-cased, and
-- nothing is ever deleted - the same rule every list in this shop follows.
--
-- Written as INSERT ... WHERE NOT EXISTS instead of INSERT OR IGNORE on purpose: the partial unique
-- index covers live rows only, so a city the owner already added (and possibly put away) is left
-- exactly as he left it. This migration must never resurrect a name he removed.
INSERT INTO places(name, type, active, created_at)
SELECT 'Gujranwala', 'supplier', 1, datetime('now','localtime')
WHERE NOT EXISTS (SELECT 1 FROM places WHERE name = 'Gujranwala' COLLATE NOCASE);

INSERT INTO places(name, type, active, created_at)
SELECT 'Sargodha', 'supplier', 1, datetime('now','localtime')
WHERE NOT EXISTS (SELECT 1 FROM places WHERE name = 'Sargodha' COLLATE NOCASE);

INSERT INTO places(name, type, active, created_at)
SELECT 'Faisalabad', 'supplier', 1, datetime('now','localtime')
WHERE NOT EXISTS (SELECT 1 FROM places WHERE name = 'Faisalabad' COLLATE NOCASE);

INSERT INTO places(name, type, active, created_at)
SELECT 'Lahore', 'supplier', 1, datetime('now','localtime')
WHERE NOT EXISTS (SELECT 1 FROM places WHERE name = 'Lahore' COLLATE NOCASE);

INSERT INTO places(name, type, active, created_at)
SELECT 'Kot Momin', 'supplier', 1, datetime('now','localtime')
WHERE NOT EXISTS (SELECT 1 FROM places WHERE name = 'Kot Momin' COLLATE NOCASE);
