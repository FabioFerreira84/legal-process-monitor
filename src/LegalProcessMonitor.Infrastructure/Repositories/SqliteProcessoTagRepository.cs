using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using LegalProcessMonitor.Domain.Entities;
using LegalProcessMonitor.Domain.Interfaces;
using Microsoft.Data.Sqlite;

namespace LegalProcessMonitor.Infrastructure.Repositories;

public sealed class SqliteProcessoTagRepository : IProcessoTagRepository
{
    private readonly string _connectionString;

    public SqliteProcessoTagRepository(string connectionString)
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

            CREATE TABLE IF NOT EXISTS processo_tags (
                id TEXT PRIMARY KEY,
                tenant_id TEXT NOT NULL,
                numero_cnj_limpo TEXT NOT NULL,
                nome TEXT NOT NULL,
                cor_hex TEXT NOT NULL,
                criado_em_utc TEXT NOT NULL
            );

            CREATE UNIQUE INDEX IF NOT EXISTS idx_processo_tags_unique
                ON processo_tags(tenant_id, numero_cnj_limpo, lower(nome));
        ";
        cmd.ExecuteNonQuery();
    }

    public async Task<IReadOnlyList<ProcessoTag>> ListarAsync(string tenantId, string numeroCnjLimpo, CancellationToken ct = default)
    {
        await using var conn = new SqliteConnection(_connectionString);
        await conn.OpenAsync(ct);

        await using var cmd = conn.CreateCommand();
        cmd.CommandText = @"
            SELECT id, tenant_id, numero_cnj_limpo, nome, cor_hex, criado_em_utc
            FROM processo_tags
            WHERE tenant_id = $tenant AND numero_cnj_limpo = $cnj
            ORDER BY nome ASC;
        ";
        cmd.Parameters.AddWithValue("$tenant", tenantId);
        cmd.Parameters.AddWithValue("$cnj", numeroCnjLimpo);

        var lista = new List<ProcessoTag>();
        await using var reader = await cmd.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            var criado = DateTime.TryParse(reader.GetString(5), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var dt)
                ? dt
                : DateTime.UtcNow;
            lista.Add(new ProcessoTag(
                reader.GetString(0),
                reader.GetString(1),
                reader.GetString(2),
                reader.GetString(3),
                reader.GetString(4),
                criado));
        }
        return lista;
    }

    public async Task<ProcessoTag> AdicionarAsync(string tenantId, string numeroCnjLimpo, string nome, string corHex, CancellationToken ct = default)
    {
        var id = Guid.NewGuid().ToString("N")[..12];
        var criado = DateTime.UtcNow;

        await using var conn = new SqliteConnection(_connectionString);
        await conn.OpenAsync(ct);

        await using var cmd = conn.CreateCommand();
        cmd.CommandText = @"
            INSERT OR IGNORE INTO processo_tags (id, tenant_id, numero_cnj_limpo, nome, cor_hex, criado_em_utc)
            VALUES ($id, $tenant, $cnj, $nome, $cor, $criado);
        ";
        cmd.Parameters.AddWithValue("$id", id);
        cmd.Parameters.AddWithValue("$tenant", tenantId);
        cmd.Parameters.AddWithValue("$cnj", numeroCnjLimpo);
        cmd.Parameters.AddWithValue("$nome", nome);
        cmd.Parameters.AddWithValue("$cor", corHex);
        cmd.Parameters.AddWithValue("$criado", criado.ToString("O", CultureInfo.InvariantCulture));
        await cmd.ExecuteNonQueryAsync(ct);

        return new ProcessoTag(id, tenantId, numeroCnjLimpo, nome, corHex, criado);
    }

    public async Task<bool> RemoverAsync(string tenantId, string numeroCnjLimpo, string tagId, CancellationToken ct = default)
    {
        await using var conn = new SqliteConnection(_connectionString);
        await conn.OpenAsync(ct);

        await using var cmd = conn.CreateCommand();
        cmd.CommandText = @"
            DELETE FROM processo_tags
            WHERE id = $id AND tenant_id = $tenant AND numero_cnj_limpo = $cnj;
        ";
        cmd.Parameters.AddWithValue("$id", tagId);
        cmd.Parameters.AddWithValue("$tenant", tenantId);
        cmd.Parameters.AddWithValue("$cnj", numeroCnjLimpo);

        return await cmd.ExecuteNonQueryAsync(ct) > 0;
    }
}
