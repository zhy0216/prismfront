-- The original submission time and both card snapshots survive review.
ALTER TABLE suggestions ADD COLUMN status TEXT NOT NULL DEFAULT 'pending'
  CHECK (status IN ('pending', 'done'));
