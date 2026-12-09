-- POS search layout (owner 2026-12-02, "نیکسٹ" step 2): where the counter search shows medicines.
-- side = current side search (DEFAULT), dropdown = top search with a half-screen detail list,
-- fullscreen = top search with a full-screen photo grid. One key, three values, owner-controlled.
INSERT OR IGNORE INTO settings(key, value, updated_at)
VALUES('pos.searchLayout', '"side"', datetime('now','localtime'));
