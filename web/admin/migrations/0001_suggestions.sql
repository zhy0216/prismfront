CREATE TABLE sessions (
  digest TEXT PRIMARY KEY,
  expires INTEGER NOT NULL
);
CREATE INDEX sessions_expiry ON sessions (expires);

-- Keep both snapshots so a new release cannot change the meaning of an old suggestion.
CREATE TABLE suggestions (
  card_id TEXT PRIMARY KEY,
  version TEXT NOT NULL,
  bundle_id TEXT NOT NULL,
  original TEXT NOT NULL,
  proposed TEXT NOT NULL,
  note TEXT NOT NULL,
  updated_at TEXT NOT NULL
);
