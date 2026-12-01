-- Portion 3: durable identity for one logical write request.
-- A form that starts a write creates a row here first (status pending). The business write then
-- fills in status/result in the SAME transaction. A crash between the two leaves a pending row,
-- which the next app start marks unknown: it is never silently retried, the shop's owner must
-- verify first. This table is append-mostly and is never cleaned up.
CREATE TABLE IF NOT EXISTS operation_identity (
    operation_id TEXT PRIMARY KEY,
    shop_key     TEXT NOT NULL,
    operation    TEXT NOT NULL,
    content_hash TEXT NOT NULL,
    status       TEXT NOT NULL CHECK (status IN ('pending', 'committed', 'unknown', 'failed', 'resolved')),
    result_json  TEXT,
    note         TEXT,
    created_at   TEXT NOT NULL,
    finished_at  TEXT
);

CREATE INDEX IF NOT EXISTS ix_operation_identity_status ON operation_identity(status);
CREATE INDEX IF NOT EXISTS ix_operation_identity_operation ON operation_identity(operation, created_at);
