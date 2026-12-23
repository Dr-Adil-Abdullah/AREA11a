-- Snapshot the buyer's loyalty award terms per sale so later returns can reverse only
-- the points that bill actually earned, using the rate in force when it was paid.
-- Legacy rows remain at tracking_version 0; future sales opt in transactionally.
ALTER TABLE sales ADD COLUMN loyalty_tracking_version INTEGER NOT NULL DEFAULT 0
  CHECK (loyalty_tracking_version IN (0, 1));
ALTER TABLE sales ADD COLUMN loyalty_points_earned INTEGER NOT NULL DEFAULT 0
  CHECK (loyalty_points_earned >= 0);
ALTER TABLE sales ADD COLUMN loyalty_points_reversed INTEGER NOT NULL DEFAULT 0
  CHECK (loyalty_points_reversed >= 0 AND loyalty_points_reversed <= loyalty_points_earned);
ALTER TABLE sales ADD COLUMN loyalty_rupees_per_point INTEGER NOT NULL DEFAULT 100
  CHECK (loyalty_rupees_per_point > 0);
