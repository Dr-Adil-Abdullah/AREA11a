-- Forward repair for held carts: preserve the prescription Doctor when a cart is parked.
-- Migration 065 was shipped in two forms: some databases already have this column, while the
-- current 065 file does not. MigrationRunner applies this statement only when the column is absent,
-- so an already-applied 065 migration is never edited and an old Doctor attribution is not lost.
ALTER TABLE held_carts ADD COLUMN doctor_id INTEGER REFERENCES customers(id);
