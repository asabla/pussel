using Npgsql;
using System.Text.Json;

namespace Pussel;

public record Snapshot<T>(T Data, string Release, DateTimeOffset Retrieved);

public record Readiness(string Id, string State, DateTimeOffset? Retrieved, string? LastFailure);

// PostgreSQL storage shared by the graph and its local worker. A dataset fits in
// one row. Readers never observe a partially filled table or a half-swapped release.
public sealed class Store(string connectionString, TimeProvider clock)
{
    public DateTimeOffset Now => clock.GetUtcNow();

    private NpgsqlConnection Open()
    {
        var connection = new NpgsqlConnection(connectionString);
        connection.Open();
        return connection;
    }

    private static NpgsqlCommand Command(NpgsqlConnection db, string sql, params object?[] values)
    {
        var command = db.CreateCommand();
        command.CommandText = sql;
        for (int i = 0; i < values.Length; i++)
        {
            command.Parameters.AddWithValue($"@p{i}", values[i] ?? DBNull.Value);
        }

        return command;
    }

    public void Migrate()
    {
        using var db = Open();
        using var tx = db.BeginTransaction();
        using var migration = Command(db, """
            SELECT pg_advisory_xact_lock(7527031);
            CREATE SCHEMA IF NOT EXISTS pussel;
            CREATE TABLE IF NOT EXISTS pussel.datasets (
                id TEXT PRIMARY KEY, payload TEXT, retrieved BIGINT, release TEXT,
                failure TEXT, retry BIGINT, lease BIGINT, prior TEXT
            );
            CREATE TABLE IF NOT EXISTS pussel.calls (at BIGINT NOT NULL);
            """);
        migration.ExecuteNonQuery();

        tx.Commit();
    }

    public Snapshot<T>? Read<T>(string id, TimeSpan maxAge)
    {
        using var db = Open();
        using var query = Command(db, """
            SELECT payload,release,retrieved FROM pussel.datasets WHERE id=@p0 AND payload IS NOT NULL
            AND retrieved BETWEEN @p1 AND @p2
            """, id, (Now - maxAge).ToUnixTimeSeconds(), Now.ToUnixTimeSeconds());
        using var row = query.ExecuteReader();
        return row.Read() ? new(JsonSerializer.Deserialize<T>(row.GetString(0))!, row.GetString(1),
            DateTimeOffset.FromUnixTimeSeconds(row.GetInt64(2))) : null;
    }

    public Readiness Status(string id, TimeSpan maxAge)
    {
        using var db = Open();
        using var command = Command(db, "SELECT retrieved, failure FROM pussel.datasets WHERE id=@p0", id);
        using var row = command.ExecuteReader();
        if (!row.Read())
        {
            return new(id, "pending", null, null);
        }

        DateTimeOffset? retrieved = row.IsDBNull(0) ? null : DateTimeOffset.FromUnixTimeSeconds(row.GetInt64(0));
        var failure = row.IsDBNull(1) ? null : row.GetString(1);
        var state = ReadinessState(retrieved, failure, maxAge);
        return new(id, state, retrieved, failure);
    }

    private string ReadinessState(DateTimeOffset? retrieved, string? failure, TimeSpan maxAge)
    {
        if (retrieved is null)
        {
            return failure ?? "pending";
        }

        if (retrieved < Now - maxAge || retrieved > Now)
        {
            return "expired";
        }

        return failure is null ? "ready" : "degraded";
    }

    // One writer per import, with crash recovery. HTTP attempts time out well
    // before the lease ends. Manual refresh bypasses scheduling, never the lease.
    public bool Claim(string id, TimeSpan interval, bool force)
    {
        using var db = Open();
        using var sql = Command(db, """
            INSERT INTO pussel.datasets AS current_data(id,lease) VALUES(@p0,@p1)
            ON CONFLICT(id) DO UPDATE SET lease=excluded.lease
              WHERE COALESCE(current_data.lease,0)<=@p2 AND (@p3 OR
              (COALESCE(current_data.retry,0)<=@p2 AND COALESCE(current_data.retrieved,0)<=@p4))
            """, id, Now.AddMinutes(2).ToUnixTimeSeconds(), Now.ToUnixTimeSeconds(),
            force, (Now - interval).ToUnixTimeSeconds());
        return sql.ExecuteNonQuery() == 1;
    }

    public void Publish<T>(string id, Snapshot<T> staged, bool seed = false)
    {
        using var db = Open();
        using var sql = Command(db, """
            INSERT INTO pussel.datasets AS current_data(id,payload,release,retrieved) VALUES(@p0,@p1,@p2,@p3)
            ON CONFLICT(id) DO UPDATE SET prior=CASE WHEN current_data.payload IS DISTINCT FROM excluded.payload
                THEN to_jsonb(current_data) - 'prior' ELSE current_data.prior::jsonb END::text,
              payload=excluded.payload,release=excluded.release,
              retrieved=excluded.retrieved,failure=NULL,retry=NULL,lease=NULL
              WHERE (NOT @p4 OR (current_data.payload IS NULL AND current_data.lease IS NULL))
                AND (current_data.release IS NULL OR current_data.release<=excluded.release)
            """, id, JsonSerializer.Serialize(staged.Data), staged.Release, staged.Retrieved.ToUnixTimeSeconds(), seed);
        if (sql.ExecuteNonQuery() == 0 && !seed)
        {
            throw new InvalidDataException("Older release rejected.");
        }
    }

    public void Fail(string id, string reason, bool discard = false)
    {
        using var db = Open();
        using var sql = Command(db, """
            INSERT INTO pussel.datasets AS current_data(id,failure,retry) VALUES(@p0,@p1,@p2)
            ON CONFLICT(id) DO UPDATE SET failure=@p1, retry=@p2, lease=NULL,
              prior=CASE WHEN @p3 THEN NULL ELSE current_data.prior END,
              payload=CASE WHEN @p3 THEN NULL ELSE current_data.payload END,
              retrieved=CASE WHEN @p3 THEN NULL ELSE current_data.retrieved END,
              release=CASE WHEN @p3 THEN NULL ELSE current_data.release END
            """, id, reason, Now.AddMinutes(15).ToUnixTimeSeconds(), discard);
        sql.ExecuteNonQuery();
    }

    // Reserve capacity transactionally across the host, worker and bulk command.
    public bool ReservePxCall()
    {
        using var db = Open();
        using var tx = db.BeginTransaction();
        var now = Now.ToUnixTimeMilliseconds();

        using var gate = Command(db, "SELECT pg_advisory_xact_lock(7527032)");
        gate.ExecuteNonQuery();

        using var clear = Command(db, "DELETE FROM pussel.calls WHERE at<=@p0", now - 10_000);
        clear.Transaction = tx;
        clear.ExecuteNonQuery();

        using var insert = Command(db, "INSERT INTO pussel.calls SELECT @p0 WHERE (SELECT COUNT(*) FROM pussel.calls)<20", now);
        insert.Transaction = tx;
        var reserved = insert.ExecuteNonQuery() == 1;

        tx.Commit();
        return reserved;
    }
}
