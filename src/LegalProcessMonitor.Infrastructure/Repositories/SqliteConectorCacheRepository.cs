using System;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using LegalProcessMonitor.Domain.Interfaces;
using Microsoft.Data.Sqlite;

namespace LegalProcessMonitor.Infrastructure.Repositories;

/// <summary>
/// Cache persistente em SQLite (WAL) com expiração TTL para respostas de conectores externos (DJEN/DataJud/STJ).
/// Reduz latência em consultas repetidas e evita bloqueios por taxa (HTTP 429).
/// </summary>
public sealed class SqliteConectorCacheRepository : IConectorCacheRepository
{
    private readonly string _connectionString;

    public SqliteConectorCacheRepository(string connectionString)
    {
        _connectionString = string.IsNullOrWhiteSpace(connectionString)
            ? "Data Source=legalmonitor.db"
            : connectionString;

        InicializarBanco();
    }

    private void InicializarBanco()
    {
        using var conn = new SqliteConnection(_connectionString);
        conn.Open();

        using var cmd = conn.CreateCommand();
        cmd.CommandText = @"
            PRAGMA journal_mode=WAL;
            PRAGMA busy_timeout=5000;

            CREATE TABLE IF NOT EXISTS conector_cache (
                chave TEXT PRIMARY KEY,
                payload_json TEXT NOT NULL,
                expira_em_utc TEXT NOT NULL
            );
        ";
        cmd.ExecuteNonQuery();
    }

    public async Task<string?> ObterAsync(string chave, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(chave)) return null;

        await using var conn = new SqliteConnection(_connectionString);
        await conn.OpenAsync(ct);

        await using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT payload_json, expira_em_utc FROM conector_cache WHERE chave = $chave LIMIT 1";
        cmd.Parameters.AddWithValue("$chave", chave);

        await using var reader = await cmd.ExecuteReaderAsync(ct);
        if (!await reader.ReadAsync(ct)) return null;

        var payload = reader.GetString(0);
        var expiraRaw = reader.GetString(1);

        if (DateTimeOffset.TryParse(expiraRaw, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var expiraEm)
            && expiraEm > DateTimeOffset.UtcNow)
        {
            return payload;
        }

        // Remove entrada expirada
        await reader.CloseAsync();
        await using var del = conn.CreateCommand();
        del.CommandText = "DELETE FROM conector_cache WHERE chave = $chave";
        del.Parameters.AddWithValue("$chave", chave);
        await del.ExecuteNonQueryAsync(ct);

        return null;
    }

    public async Task SalvarAsync(string chave, string payloadJson, TimeSpan ttl, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(chave) || ttl <= TimeSpan.Zero) return;

        var expiraEm = DateTimeOffset.UtcNow.Add(ttl).ToString("O", CultureInfo.InvariantCulture);

        await using var conn = new SqliteConnection(_connectionString);
        await conn.OpenAsync(ct);

        await using var cmd = conn.CreateCommand();
        cmd.CommandText = @"
            INSERT INTO conector_cache (chave, payload_json, expira_em_utc)
            VALUES ($chave, $payload, $expira)
            ON CONFLICT(chave) DO UPDATE SET
                payload_json = excluded.payload_json,
                expira_em_utc = excluded.expira_em_utc;
        ";
        cmd.Parameters.AddWithValue("$chave", chave);
        cmd.Parameters.AddWithValue("$payload", payloadJson);
        cmd.Parameters.AddWithValue("$expira", expiraEm);

        await cmd.ExecuteNonQueryAsync(ct);
    }
}
