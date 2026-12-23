-- 066: no-bill returns keep a rate per selected unit on every line.
-- Historical PRs did not save rates; leave their rate at zero rather than inventing one from the
-- old header refund, which was distributed equally between lines and did not prove any item price.
ALTER TABLE provisional_items
    ADD COLUMN unit_rate_paisa INTEGER NOT NULL DEFAULT 0;
