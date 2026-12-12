-- A shelf can go minus, be counted, and go minus again. Keep both decisions.
-- MigrationRunner executes the copy and replacement in a single transaction.
ALTER TABLE alert_dismissals RENAME TO alert_dismissals_before_056;
CREATE TABLE alert_dismissals (
    id INTEGER PRIMARY KEY AUTOINCREMENT,
    alert_key TEXT NOT NULL,
    alert_type TEXT NOT NULL,
    entity_id INTEGER,
    reason TEXT NOT NULL,
    user_id INTEGER,
    user_name TEXT,
    created_at TEXT NOT NULL DEFAULT (datetime('now','localtime')),
    restored_at TEXT
);
INSERT INTO alert_dismissals(id, alert_key, alert_type, entity_id, reason, user_id, user_name, created_at)
SELECT id, alert_key, alert_type, entity_id, reason, user_id, user_name, created_at FROM alert_dismissals_before_056;
DROP TABLE alert_dismissals_before_056;
CREATE INDEX idx_alert_dismiss_type ON alert_dismissals(alert_type);
CREATE INDEX idx_alert_dismiss_latest ON alert_dismissals(alert_key, id DESC);
