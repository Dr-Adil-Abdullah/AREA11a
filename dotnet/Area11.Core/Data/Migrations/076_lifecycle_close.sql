-- Lifecycle close evidence: a bin can be closed by its cabinet or independently by the owner.
-- NULL means active; the two explicit reasons let cabinet reopening restore only structural bins.
ALTER TABLE physical_audit_bins ADD COLUMN close_reason TEXT
    CHECK (close_reason IS NULL OR close_reason IN ('bin', 'cabinet'));

-- Do not backfill from active=0 here: this ordinary migration must also be safe on an upgrade
-- fixture where 075 has not run yet. A legacy NULL reason is deliberately not cabinet-caused;
-- cabinet reopening restores only an explicit 'cabinet' reason, so old closes stay closed.
