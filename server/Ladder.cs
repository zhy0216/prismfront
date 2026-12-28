using Microsoft.Data.Sqlite;
using System.Security.Cryptography;
using System.Text.Json;

namespace Prismfront;

/// <summary>The lobby lock serializes access to this connection.</summary>
internal sealed class Ladder : IDisposable
{
    private const long SessionSeconds = 90L * 24 * 60 * 60;
    private readonly SqliteConnection _db;
    private readonly TimeProvider _clock;

    public Ladder(string path, TimeProvider? clock = null)
    {
        _clock = clock ?? TimeProvider.System;
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        _db = new(new SqliteConnectionStringBuilder { DataSource = path, Pooling = false, ForeignKeys = true }.ToString());
        _db.Open();
        using var create = _db.CreateCommand();
        create.CommandText = """
            CREATE TABLE IF NOT EXISTS players (
                name TEXT PRIMARY KEY COLLATE NOCASE,
                key_hash BLOB NOT NULL,
                rating INTEGER NOT NULL DEFAULT 1000,
                wins INTEGER NOT NULL DEFAULT 0,
                losses INTEGER NOT NULL DEFAULT 0,
                draws INTEGER NOT NULL DEFAULT 0
            );
            CREATE INDEX IF NOT EXISTS standings ON players (rating DESC, wins DESC, name)
                WHERE wins + losses + draws > 0;
            CREATE TABLE IF NOT EXISTS email_bindings (
                name TEXT PRIMARY KEY COLLATE NOCASE REFERENCES players(name),
                email TEXT NOT NULL UNIQUE COLLATE NOCASE
            );
            CREATE TABLE IF NOT EXISTS email_sessions (
                key_hash BLOB PRIMARY KEY,
                name TEXT NOT NULL COLLATE NOCASE REFERENCES email_bindings(name),
                expires_at INTEGER NOT NULL
            );
            CREATE INDEX IF NOT EXISTS session_expiry ON email_sessions(expires_at);
            CREATE TABLE IF NOT EXISTS deck_revisions (
                seq INTEGER PRIMARY KEY,
                name TEXT NOT NULL COLLATE NOCASE REFERENCES email_bindings(name),
                revision_id TEXT NOT NULL,
                revision TEXT NOT NULL,
                UNIQUE(name, revision_id)
            );
            CREATE INDEX IF NOT EXISTS deck_history ON deck_revisions(name, seq);
            CREATE TABLE IF NOT EXISTS story_progress (
                name TEXT PRIMARY KEY COLLATE NOCASE REFERENCES email_bindings(name),
                cleared INTEGER NOT NULL CHECK (cleared >= 0),
                puzzles INTEGER NOT NULL DEFAULT 0
            );
            """;
        create.ExecuteNonQuery();
        create.CommandText = "SELECT COUNT(*) FROM pragma_table_info('story_progress') WHERE name = 'puzzles'";
        if ((long)create.ExecuteScalar()! == 0)
        {
            create.CommandText = "ALTER TABLE story_progress ADD COLUMN puzzles INTEGER NOT NULL DEFAULT 0";
            create.ExecuteNonQuery();
        }
    }

    public void Dispose() => _db.Dispose();

    // Each device can have an older offline save. Merge and read in one statement
    // so a retry or an out-of-order request can never take a win away.
    public StoryProgress SyncStory(string name, StoryProgress progress)
    {
        using var cmd = _db.CreateCommand();
        cmd.CommandText = """
            INSERT INTO story_progress(name, cleared, puzzles) VALUES ($name, $cleared, $puzzles)
            ON CONFLICT(name) DO UPDATE SET cleared = MAX(cleared, excluded.cleared),
                puzzles = puzzles | excluded.puzzles
            RETURNING cleared, puzzles;
            """;
        cmd.Parameters.AddWithValue("$name", name);
        cmd.Parameters.AddWithValue("$cleared", progress.Cleared);
        cmd.Parameters.AddWithValue("$puzzles", progress.Puzzles);
        using var reader = cmd.ExecuteReader();
        reader.Read();
        return new(reader.GetInt32(0), reader.GetInt32(1));
    }

    // Only matchmaking can create these identities. Neither a guest nor an email
    // registration can use the reserved separator or authenticate with an empty hash.
    public void EnsureBot(string name)
    {
        if (!RankedProtocol.IsBotName(name) || RankedProtocol.ValidName(name))
            throw new ArgumentException("Expected a reserved bot name.", nameof(name));
        using var cmd = _db.CreateCommand();
        cmd.CommandText = "INSERT INTO players(name, key_hash) VALUES ($name, X'') ON CONFLICT(name) DO NOTHING";
        cmd.Parameters.AddWithValue("$name", name);
        cmd.ExecuteNonQuery();
    }

    public bool IsBound(string name)
    {
        using var cmd = _db.CreateCommand();
        cmd.CommandText = "SELECT 1 FROM email_bindings WHERE name = $name";
        cmd.Parameters.AddWithValue("$name", name);
        return cmd.ExecuteScalar() != null;
    }

    public string? Login(string name, byte[] key, bool sessionOnly = false)
    {
        if (!RankedProtocol.ValidName(name) || key.Length != 32) return null;
        if (!sessionOnly && !IsBound(name)) return LoginGuest(name, key);

        long now = _clock.GetUtcNow().ToUnixTimeSeconds();
        using var cmd = _db.CreateCommand();
        cmd.CommandText = """
            UPDATE email_sessions SET expires_at = $expires
            WHERE key_hash = $hash AND name = $name AND expires_at > $now
            RETURNING name;
            """;
        cmd.Parameters.AddWithValue("$name", name);
        cmd.Parameters.AddWithValue("$hash", SHA256.HashData(key));
        cmd.Parameters.AddWithValue("$now", now);
        cmd.Parameters.AddWithValue("$expires", now + SessionSeconds);
        return cmd.ExecuteScalar() as string;
    }

    // A first login reserves the name. Never replace a key when a name is taken.
    private string? LoginGuest(string name, byte[] key, SqliteTransaction? transaction = null)
    {
        var hash = SHA256.HashData(key);
        using var cmd = _db.CreateCommand();
        cmd.Transaction = transaction;
        cmd.CommandText = """
            INSERT INTO players(name, key_hash) VALUES ($name, $hash) ON CONFLICT(name) DO NOTHING;
            SELECT name, key_hash FROM players WHERE name = $name
                AND NOT EXISTS (SELECT 1 FROM email_bindings WHERE name = $name);
            """;
        cmd.Parameters.AddWithValue("$name", name);
        cmd.Parameters.AddWithValue("$hash", hash);
        using var reader = cmd.ExecuteReader();
        return reader.Read() && CryptographicOperations.FixedTimeEquals(hash, (byte[])reader[1])
            ? reader.GetString(0) : null;
    }

    // Only called after verifying the email. A returning user keeps their original
    // player, even if this device currently has a different guest profile.
    public (string Name, byte[] Key, bool Created)? LoginByEmail(string email, string name, byte[] guestKey)
    {
        using var transaction = _db.BeginTransaction();
        using var find = _db.CreateCommand();
        find.Transaction = transaction;
        find.CommandText = "SELECT name FROM email_bindings WHERE email = $email";
        find.Parameters.AddWithValue("$email", email);
        string? canonical = find.ExecuteScalar() as string;
        bool created = canonical == null;
        if (canonical == null)
        {
            if (!RankedProtocol.ValidName(name) || guestKey.Length != 32) return null;
            canonical = LoginGuest(name, guestKey, transaction);
            if (canonical == null) return null;

            // Rotate the old guest digest even if this DB is later opened by a legacy server.
            using var bind = _db.CreateCommand();
            bind.Transaction = transaction;
            bind.CommandText = """
                INSERT INTO email_bindings(name, email) VALUES ($name, $email);
                UPDATE players SET key_hash = $retired WHERE name = $name;
                """;
            bind.Parameters.AddWithValue("$name", canonical);
            bind.Parameters.AddWithValue("$email", email);
            bind.Parameters.AddWithValue("$retired", RandomNumberGenerator.GetBytes(32));
            bind.ExecuteNonQuery();
        }

        long now = _clock.GetUtcNow().ToUnixTimeSeconds();
        byte[] key = RandomNumberGenerator.GetBytes(32);
        using var issue = _db.CreateCommand();
        issue.Transaction = transaction;
        issue.CommandText = """
            DELETE FROM email_sessions WHERE expires_at <= $now;
            INSERT INTO email_sessions(key_hash, name, expires_at) VALUES ($hash, $name, $expires);
            """;
        issue.Parameters.AddWithValue("$now", now);
        issue.Parameters.AddWithValue("$hash", SHA256.HashData(key));
        issue.Parameters.AddWithValue("$name", canonical);
        issue.Parameters.AddWithValue("$expires", now + SessionSeconds);
        issue.ExecuteNonQuery();
        transaction.Commit();
        return (canonical, key, created);
    }

    public void Logout(string name, byte[] keyHash)
    {
        using var cmd = _db.CreateCommand();
        cmd.CommandText = "DELETE FROM email_sessions WHERE key_hash = $hash AND name = $name";
        cmd.Parameters.AddWithValue("$hash", keyHash);
        cmd.Parameters.AddWithValue("$name", name);
        cmd.ExecuteNonQuery();
    }

    // A dropped reply can cause a retry. Only acknowledge the same immutable
    // revision, and page by arrival order even for old saves from offline devices.
    public DeckSyncPage? SyncDecks(string name, long after, DeckRevision? upload)
    {
        if (upload != null)
        {
            using var append = _db.CreateCommand();
            append.CommandText = """
                INSERT INTO deck_revisions(name, revision_id, revision) VALUES ($name, $id, $revision)
                ON CONFLICT(name, revision_id) DO NOTHING;
                """;
            append.Parameters.AddWithValue("$name", name);
            append.Parameters.AddWithValue("$id", upload.Id);
            append.Parameters.AddWithValue("$revision", JsonSerializer.Serialize(upload, JsonSerializerOptions.Web));
            if (append.ExecuteNonQuery() == 0)
            {
                append.CommandText = "SELECT revision FROM deck_revisions WHERE name = $name AND revision_id = $id";
                if (append.ExecuteScalar() is not string saved ||
                    JsonSerializer.Deserialize<DeckRevision>(saved, JsonSerializerOptions.Web)?.SameContents(upload) != true)
                    return null;
            }
        }

        const int pageSize = 32;
        using var query = _db.CreateCommand();
        query.CommandText = """
            SELECT seq, revision FROM deck_revisions
            WHERE name = $name AND seq > $after ORDER BY seq LIMIT $limit;
            """;
        query.Parameters.AddWithValue("$name", name);
        query.Parameters.AddWithValue("$after", after);
        query.Parameters.AddWithValue("$limit", pageSize + 1);
        using var reader = query.ExecuteReader();
        var revisions = new List<DeckRevision>();
        while (reader.Read())
        {
            if (revisions.Count == pageSize) return new(after, [.. revisions], true);
            after = reader.GetInt64(0);
            revisions.Add(JsonSerializer.Deserialize<DeckRevision>(reader.GetString(1), JsonSerializerOptions.Web)!);
        }
        return new(after, [.. revisions], false);
    }

    public Ranking Read(string name, bool queued = false)
    {
        using var cmd = _db.CreateCommand();
        cmd.CommandText = """
            WITH ranked AS (
                SELECT name, rating, wins, losses, draws,
                    ROW_NUMBER() OVER (ORDER BY rating DESC, wins DESC, name) AS rank
                FROM players WHERE wins + losses + draws > 0
            )
            SELECT * FROM ranked WHERE rank <= $count OR name = $name ORDER BY rank;
            """;
        cmd.Parameters.AddWithValue("$count", RankedProtocol.TopCount);
        cmd.Parameters.AddWithValue("$name", name);
        using var reader = cmd.ExecuteReader();
        var top = new List<Standing>();
        Standing me = new(name);
        while (reader.Read())
        {
            Standing entry = new(reader.GetString(0), reader.GetInt32(1), reader.GetInt32(2),
                reader.GetInt32(3), reader.GetInt32(4), reader.GetInt32(5));
            if (entry.Name == name) me = entry;
            if (entry.Rank <= RankedProtocol.TopCount) top.Add(entry);
        }
        return new(me, top.ToArray(), queued);
    }

    // Only one game can own either player. Both changes commit or neither does.
    public int Settle(Standing a, Standing b, object winner)
    {
        double expected = 1 / (1 + Math.Pow(10, (b.Rating - a.Rating) / 400.0));
        double score = winner switch { 0 => 1, 1 => 0, "draw" => 0.5, _ => throw new InvalidDataException() };
        int delta = (int)Math.Round(32 * (score - expected), MidpointRounding.AwayFromZero);
        using var transaction = _db.BeginTransaction();
        void Update(Standing player, int change, double result)
        {
            using var cmd = _db.CreateCommand();
            cmd.Transaction = transaction;
            cmd.CommandText = """
                UPDATE players SET rating = rating + $change,
                    wins = wins + $won, losses = losses + $lost, draws = draws + $draw
                WHERE name = $name AND rating = $rating;
                """;
            cmd.Parameters.AddWithValue("$name", player.Name);
            cmd.Parameters.AddWithValue("$rating", player.Rating);
            cmd.Parameters.AddWithValue("$change", change);
            cmd.Parameters.AddWithValue("$won", result == 1);
            cmd.Parameters.AddWithValue("$lost", result == 0);
            cmd.Parameters.AddWithValue("$draw", result == 0.5);
            if (cmd.ExecuteNonQuery() != 1) throw new InvalidOperationException("Player rating changed during a match.");
        }
        Update(a, delta, score);
        Update(b, -delta, 1 - score);
        transaction.Commit();
        return delta;
    }
}
