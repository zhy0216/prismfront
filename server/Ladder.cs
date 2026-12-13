using Microsoft.Data.Sqlite;
using System.Security.Cryptography;

namespace Prismfront;

/// <summary>The lobby lock serializes access to this connection.</summary>
internal sealed class Ladder : IDisposable
{
    private readonly SqliteConnection _db;

    public Ladder(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        _db = new(new SqliteConnectionStringBuilder { DataSource = path, Pooling = false }.ToString());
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
            """;
        create.ExecuteNonQuery();
    }

    public void Dispose() => _db.Dispose();

    // A first login reserves the name. Never replace a key when a name is taken.
    public string? Login(string name, byte[] key)
    {
        var hash = SHA256.HashData(key);
        using var cmd = _db.CreateCommand();
        cmd.CommandText = """
            INSERT INTO players(name, key_hash) VALUES ($name, $hash) ON CONFLICT(name) DO NOTHING;
            SELECT name, key_hash FROM players WHERE name = $name;
            """;
        cmd.Parameters.AddWithValue("$name", name);
        cmd.Parameters.AddWithValue("$hash", hash);
        using var reader = cmd.ExecuteReader();
        return reader.Read() && CryptographicOperations.FixedTimeEquals(hash, (byte[])reader[1])
            ? reader.GetString(0) : null;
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
