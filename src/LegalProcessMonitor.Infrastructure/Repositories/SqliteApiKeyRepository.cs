using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using LegalProcessMonitor.Domain.Entities;
using LegalProcessMonitor.Domain.Interfaces;
using Microsoft.Data.Sqlite;

namespace LegalProcessMonitor.Infrastructure.Repositories;

/// <summary>
/// Repositório de API Keys por workspace (armazena apenas SHA-256 da chave, nunca texto puro).
/// </summary>
public sealed class SqliteApiKeyRepository : IApiKeyRepository
{
    private readonly string _connectionString;

    public SqliteApiKeyRepository(string connectionString)
    {
        _connectionString = connectionString ?? throw new ArgumentNullException(nameof(connectionString));
        InicializarBanco();
    }

    private void InicializarBanco()
    {
        using var conn = new SqliteConnection(_connectionString);
        conn.Open();

        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            PRAGMA journal_mode=WAL;

            CREATE TABLE IF NOT EXISTS api_keys (
                id TEXT PRIMARY KEY,
                tenant_id TEXT NOT NULL,
                nome TEXT NOT NULL,
                prefixo TEXT NOT NULL,
                escopo TEXT NOT NULL,
                key_hash TEXT NOT NULL UNIQUE,
                criado_em_utc TEXT NOT NULL,
                revogado_em_utc TEXT NULL,
                ultimo_uso_em_utc TEXT NULL
            );

            CREATE INDEX IF NOT EXISTS idx_api_keys_tenant ON api_keys (tenant_id);
            """;
        cmd.ExecuteNonQuery();
    }

    public async Task<ApiKeyMetadata> CriarAsync(ApiKeyMetadata meta, string keyHashSha256, CancellationToken ct = default)
    {
        var tenant = TenantValidador.NormalizarEValidar(meta.TenantId);
        var id = string.IsNullOrWhiteSpace(meta.Id) ? Guid.NewGuid().ToString("N")[..16] : meta.Id;
        var criado = meta.CriadoEmUtc == default ? DateTime.UtcNow : meta.CriadoEmUtc.ToUniversalTime();
        var salvo = meta with { Id = id, TenantId = tenant, CriadoEmUtc = criado, RevogadoEmUtc = null, UltimoUsoEmUtc = null };

        await using var conn = new SqliteConnection(_connectionString);
        await conn.OpenAsync(ct);

        await using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            INSERT INTO api_keys (id, tenant_id, nome, prefixo, escopo, key_hash, criado_em_utc, revogado_em_utc, ultimo_uso_em_utc)
            VALUES (@id, @tenant, @nome, @prefixo, @escopo, @hash, @criado, NULL, NULL);
            """;
        cmd.Parameters.AddWithValue("@id", salvo.Id);
        cmd.Parameters.AddWithValue("@tenant", salvo.TenantId);
        cmd.Parameters.AddWithValue("@nome", salvo.Nome.Trim());
        cmd.Parameters.AddWithValue("@prefixo", salvo.Prefixo);
        cmd.Parameters.AddWithValue("@escopo", salvo.Escopo);
        cmd.Parameters.AddWithValue("@hash", keyHashSha256);
        cmd.Parameters.AddWithValue("@criado", salvo.CriadoEmUtc.ToString("O", CultureInfo.InvariantCulture));

        await cmd.ExecuteNonQueryAsync(ct);
        return salvo;
    }

    public async Task<IReadOnlyList<ApiKeyMetadata>> ListarPorTenantAsync(string tenantId, CancellationToken ct = default)
    {
        var tenant = TenantValidador.NormalizarEValidar(tenantId);
        var list = new List<ApiKeyMetadata>();

        await using var conn = new SqliteConnection(_connectionString);
        await conn.OpenAsync(ct);

        await using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT id, tenant_id, nome, prefixo, escopo, criado_em_utc, revogado_em_utc, ultimo_uso_em_utc
            FROM api_keys
            WHERE tenant_id = @tenant
            ORDER BY criado_em_utc DESC;
            """;
        cmd.Parameters.AddWithValue("@tenant", tenant);

        await using var reader = await cmd.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            list.Add(Map(reader));
        }

        return list;
    }

    public async Task<ApiKeyMetadata?> ValidarERegistrarUsoAsync(string keyHashSha256, CancellationToken ct = default)
    {
        await using var conn = new SqliteConnection(_connectionString);
        await conn.OpenAsync(ct);

        await using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT id, tenant_id, nome, prefixo, escopo, criado_em_utc, revogado_em_utc, ultimo_uso_em_utc
            FROM api_keys
            WHERE key_hash = @hash
            LIMIT 1;
            """;
        cmd.Parameters.AddWithValue("@hash", keyHashSha256);

        await using var reader = await cmd.ExecuteReaderAsync(ct);
        if (!await reader.ReadAsync(ct))
            return null;

        var meta = Map(reader);
        if (meta.RevogadoEmUtc.HasValue)
            return null;

        var agora = DateTime.UtcNow;
        await using var upd = conn.CreateCommand();
        upd.CommandText = "UPDATE api_keys SET ultimo_uso_em_utc = @agora WHERE id = @id;";
        upd.Parameters.AddWithValue("@agora", agora.ToString("O", CultureInfo.InvariantCulture));
        upd.Parameters.AddWithValue("@id", meta.Id);
        await upd.ExecuteNonQueryAsync(ct);

        return meta with { UltimoUsoEmUtc = agora };
    }

    public async Task<bool> RevogarAsync(string tenantId, string id, CancellationToken ct = default)
    {
        var tenant = TenantValidador.NormalizarEValidar(tenantId);
        await using var conn = new SqliteConnection(_connectionString);
        await conn.OpenAsync(ct);

        await using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            UPDATE api_keys
            SET revogado_em_utc = @agora
            WHERE tenant_id = @tenant AND id = @id AND revogado_em_utc IS NULL;
            """;
        cmd.Parameters.AddWithValue("@agora", DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture));
        cmd.Parameters.AddWithValue("@tenant", tenant);
        cmd.Parameters.AddWithValue("@id", id);

        return await cmd.ExecuteNonQueryAsync(ct) > 0;
    }

    private static ApiKeyMetadata Map(SqliteDataReader r) => new(
        Id: r.GetString(0),
        TenantId: r.GetString(1),
        Nome: r.GetString(2),
        Prefixo: r.GetString(3),
        Escopo: r.GetString(4),
        CriadoEmUtc: DateTime.Parse(r.GetString(5), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind),
        RevogadoEmUtc: r.IsDBNull(6) ? null : DateTime.Parse(r.GetString(6), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind),
        UltimoUsoEmUtc: r.IsDBNull(7) ? null : DateTime.Parse(r.GetString(7), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind));
}
