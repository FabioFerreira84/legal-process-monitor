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
/// Armazena apenas o hash SHA-256 do token de Status Link (nunca o token em texto puro).
/// </summary>
public sealed class SqliteStatusLinkRepository : IStatusLinkRepository
{
    private readonly string _connectionString;

    public SqliteStatusLinkRepository(string connectionString)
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

            CREATE TABLE IF NOT EXISTS status_links (
                id TEXT PRIMARY KEY,
                tenant_id TEXT NOT NULL,
                token_hash TEXT NOT NULL UNIQUE,
                numero_processo TEXT NOT NULL,
                tribunal TEXT NOT NULL,
                classe TEXT NOT NULL,
                status_atual TEXT NOT NULL,
                resumo_simples TEXT NOT NULL,
                criado_em_utc TEXT NOT NULL,
                expira_em_utc TEXT NOT NULL,
                revogado_em_utc TEXT NULL
            );

            CREATE INDEX IF NOT EXISTS idx_status_links_tenant ON status_links (tenant_id, numero_processo);
            """;
        cmd.ExecuteNonQuery();
    }

    public async Task<StatusLinkProcesso> CriarAsync(StatusLinkProcesso link, string tokenHashSha256, CancellationToken ct = default)
    {
        var tenant = TenantValidador.NormalizarEValidar(link.TenantId);
        var id = string.IsNullOrWhiteSpace(link.Id) ? Guid.NewGuid().ToString("N")[..16] : link.Id;
        var criado = link.CriadoEmUtc == default ? DateTime.UtcNow : link.CriadoEmUtc.ToUniversalTime();
        var expira = link.ExpiraEmUtc.ToUniversalTime();

        var salvo = link with { Id = id, TenantId = tenant, CriadoEmUtc = criado, ExpiraEmUtc = expira, RevogadoEmUtc = null };

        await using var conn = new SqliteConnection(_connectionString);
        await conn.OpenAsync(ct);

        await using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            INSERT INTO status_links
                (id, tenant_id, token_hash, numero_processo, tribunal, classe, status_atual, resumo_simples, criado_em_utc, expira_em_utc, revogado_em_utc)
            VALUES
                (@id, @tenant, @hash, @proc, @trib, @classe, @status, @resumo, @criado, @expira, NULL);
            """;
        cmd.Parameters.AddWithValue("@id", salvo.Id);
        cmd.Parameters.AddWithValue("@tenant", salvo.TenantId);
        cmd.Parameters.AddWithValue("@hash", tokenHashSha256);
        cmd.Parameters.AddWithValue("@proc", salvo.NumeroProcesso);
        cmd.Parameters.AddWithValue("@trib", salvo.Tribunal);
        cmd.Parameters.AddWithValue("@classe", salvo.Classe);
        cmd.Parameters.AddWithValue("@status", salvo.StatusAtual);
        cmd.Parameters.AddWithValue("@resumo", salvo.ResumoSimples);
        cmd.Parameters.AddWithValue("@criado", salvo.CriadoEmUtc.ToString("O", CultureInfo.InvariantCulture));
        cmd.Parameters.AddWithValue("@expira", salvo.ExpiraEmUtc.ToString("O", CultureInfo.InvariantCulture));

        await cmd.ExecuteNonQueryAsync(ct);
        return salvo;
    }

    public async Task<IReadOnlyList<StatusLinkProcesso>> ListarPorTenantAsync(string tenantId, string? numeroProcesso = null, CancellationToken ct = default)
    {
        var tenant = TenantValidador.NormalizarEValidar(tenantId);
        var list = new List<StatusLinkProcesso>();

        await using var conn = new SqliteConnection(_connectionString);
        await conn.OpenAsync(ct);

        await using var cmd = conn.CreateCommand();
        cmd.CommandText = string.IsNullOrWhiteSpace(numeroProcesso)
            ? "SELECT id, tenant_id, numero_processo, tribunal, classe, status_atual, resumo_simples, criado_em_utc, expira_em_utc, revogado_em_utc FROM status_links WHERE tenant_id = @tenant ORDER BY criado_em_utc DESC;"
            : "SELECT id, tenant_id, numero_processo, tribunal, classe, status_atual, resumo_simples, criado_em_utc, expira_em_utc, revogado_em_utc FROM status_links WHERE tenant_id = @tenant AND numero_processo = @proc ORDER BY criado_em_utc DESC;";
        cmd.Parameters.AddWithValue("@tenant", tenant);
        if (!string.IsNullOrWhiteSpace(numeroProcesso))
            cmd.Parameters.AddWithValue("@proc", numeroProcesso.Trim());

        await using var reader = await cmd.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            list.Add(Map(reader));
        }

        return list;
    }

    public async Task<StatusLinkProcesso?> ObterAtivoPorTokenHashAsync(string tokenHashSha256, CancellationToken ct = default)
    {
        await using var conn = new SqliteConnection(_connectionString);
        await conn.OpenAsync(ct);

        await using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT id, tenant_id, numero_processo, tribunal, classe, status_atual, resumo_simples, criado_em_utc, expira_em_utc, revogado_em_utc
            FROM status_links
            WHERE token_hash = @hash
            LIMIT 1;
            """;
        cmd.Parameters.AddWithValue("@hash", tokenHashSha256);

        await using var reader = await cmd.ExecuteReaderAsync(ct);
        if (!await reader.ReadAsync(ct))
            return null;

        var link = Map(reader);
        if (link.RevogadoEmUtc.HasValue || link.ExpiraEmUtc <= DateTime.UtcNow)
            return null;

        return link;
    }

    public async Task<bool> RevogarAsync(string tenantId, string id, CancellationToken ct = default)
    {
        var tenant = TenantValidador.NormalizarEValidar(tenantId);
        await using var conn = new SqliteConnection(_connectionString);
        await conn.OpenAsync(ct);

        await using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            UPDATE status_links
            SET revogado_em_utc = @agora
            WHERE tenant_id = @tenant AND id = @id AND revogado_em_utc IS NULL;
            """;
        cmd.Parameters.AddWithValue("@agora", DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture));
        cmd.Parameters.AddWithValue("@tenant", tenant);
        cmd.Parameters.AddWithValue("@id", id);

        return await cmd.ExecuteNonQueryAsync(ct) > 0;
    }

    private static StatusLinkProcesso Map(SqliteDataReader r) => new(
        Id: r.GetString(0),
        TenantId: r.GetString(1),
        NumeroProcesso: r.GetString(2),
        Tribunal: r.GetString(3),
        Classe: r.GetString(4),
        StatusAtual: r.GetString(5),
        ResumoSimples: r.GetString(6),
        CriadoEmUtc: DateTime.Parse(r.GetString(7), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind),
        ExpiraEmUtc: DateTime.Parse(r.GetString(8), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind),
        RevogadoEmUtc: r.IsDBNull(9) ? null : DateTime.Parse(r.GetString(9), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind));
}
