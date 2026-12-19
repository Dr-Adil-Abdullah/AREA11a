-- Only new batch-scoped expiry occurrences have a deadline. Historical grouped
-- decisions contain a count, not a batch id: retain them without guessing a batch.
ALTER TABLE alert_dismissals ADD COLUMN snooze_until TEXT;
