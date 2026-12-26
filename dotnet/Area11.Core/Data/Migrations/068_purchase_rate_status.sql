-- Purchase B rate evidence: existing deliveries remain genuine/paid. A void/voided
-- marker can be recorded without deleting the historical bill, its lines, or its batches.
ALTER TABLE purchases ADD COLUMN status TEXT NOT NULL DEFAULT 'paid';
