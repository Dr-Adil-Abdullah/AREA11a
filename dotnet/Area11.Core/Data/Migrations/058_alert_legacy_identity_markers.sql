-- Preserve old alert history verbatim, but mark identities whose meaning changed when alerts
-- became product-scoped. These rows must remain visible in Ended history; they must not suppress a
-- new product identity merely because an old aggregate count/return id happens to equal a product id.
CREATE TABLE alert_dismissal_legacy_identity (
    dismissal_id INTEGER PRIMARY KEY REFERENCES alert_dismissals(id) ON DELETE CASCADE,
    identity_kind TEXT NOT NULL CHECK (identity_kind IN (
        'lowstock_group', 'quarantine_return', 'expired_group', 'expiry_legacy', 'supplier_cutoff_batch'))
);

INSERT INTO alert_dismissal_legacy_identity(dismissal_id, identity_kind)
SELECT id,
       CASE alert_type
           WHEN 'lowstock' THEN 'lowstock_group'
           WHEN 'quarantine' THEN 'quarantine_return'
           WHEN 'expired' THEN 'expired_group'
           WHEN 'expiry_soon' THEN 'expiry_legacy'
           WHEN 'supplier_cutoff' THEN 'supplier_cutoff_batch'
       END
FROM alert_dismissals
WHERE alert_type IN ('lowstock', 'quarantine', 'expired', 'expiry_soon', 'supplier_cutoff');
