using System;
using System.Threading;
using System.Threading.Tasks;
using LegalProcessMonitor.Domain.Entities;
using LegalProcessMonitor.Domain.Interfaces;
using Microsoft.Data.Sqlite;

namespace LegalProcessMonitor.Infrastructure.Repositories;

public sealed class SqlitePoloEscritorioRepository : IPoloEscritorioRepository
{
    private readonly string _connectionString;

    public SqlitePoloEscritorioRepository(string connectionString)
    {
        _connectionString = string.IsNullOrWhiteSpace(connectionString)
            ? "Data Source=legalmonitor.db"
            : connectionString;
        GarantirEsquema();
    }

    private void GarantirEsquema()
    {
        using var conn = new SqliteConnection(_connectionString);
        conn.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            PRAGMA journal_mode=WAL;
            CREATE TABLE IF NOT EXISTS processo_polo_escritorio (
                tenant_id TEXT NOT NULL,
                numero_cnj_limpo TEXT NOT NULL,
                polo INTEGER NOT NULL,
                atualizado_em_utc TEXT NOT NULL,
                PRIMARY KEY (tenant_id, numero_cnj_limpo)
            );
            """;
        cmd.ExecuteNonQuery();
    }

    public async Task<PoloEscritorio> ObterAsync(string tenantId, string numeroCnjLimpo, CancellationToken ct = default)
    {
        await using var conn = new SqliteConnection(_connectionString);
        await conn.OpenAsync(ct);
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT polo FROM processo_polo_escritorio WHERE tenant_id = $t AND numero_cnj_limpo = $c;";
        cmd.Parameters.AddWithValue("$t", tenantId.Trim().ToLowerInvariant());
        cmd.Parameters.AddWithValue("$c", numeroCnjLimpo);
        var val = await cmd.ExecuteScalarAsync(ct);
        if (val is null || val == DBNull.Value) return PoloEscritorio.Indefinido;
        return (PoloEscritorio)Convert.ToInt32(val);
    }

    public async Task SalvarAsync(string tenantId, string numeroCnjLimpo, PoloEscritorio polo, CancellationToken ct = default)
    {
        await using var conn = new SqliteConnection(_connectionString);
        await conn.OpenAsync(ct);
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            INSERT INTO processo_polo_escritorio (tenant_id, numero_cnj_limpo, polo, atualizado_em_utc)
            VALUES ($t, $c, $p, $dt)
            ON CONFLICT(tenant_id, numero_cnj_limpo) DO UPDATE SET
                polo = excluded.polo,
                atualizado_em_utc = excluded.atualizado_em_utc;
            """;
        cmd.Parameters.AddWithValue("$t", tenantId.Trim().ToLowerInvariant());
        cmd.Parameters.AddWithValue("$c", numeroCnjLimpo);
        cmd.Parameters.AddWithValue("$p", (int)polo);
        cmd.Parameters.AddWithValue("$dt", DateTime.UtcNow.ToString("O"));
        await cmd.ExecuteNonQueryAsync(ct);
    }
}
