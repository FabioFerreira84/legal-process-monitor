using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using LegalProcessMonitor.Domain.Entities;
using LegalProcessMonitor.Domain.Interfaces;
using Microsoft.Data.Sqlite;

namespace LegalProcessMonitor.Infrastructure.Repositories;

public sealed class SqliteAlertasESessaoRepositories : IRegraAlertaDjenRepository, IRefreshTokenRepository
{
    private readonly string _connectionString;

    public SqliteAlertasESessaoRepositories(string connectionString)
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
            CREATE TABLE IF NOT EXISTS regras_alerta_djen (
                id TEXT PRIMARY KEY,
                tenant_id TEXT NOT NULL,
                palavra_chave TEXT NOT NULL,
                tribunal_filtro TEXT NULL,
                prioridade TEXT NOT NULL,
                ativa INTEGER NOT NULL,
                criado_em_utc TEXT NOT NULL
            );
            CREATE INDEX IF NOT EXISTS ix_regras_alerta_tenant ON regras_alerta_djen(tenant_id);

            CREATE TABLE IF NOT EXISTS refresh_tokens (
                id TEXT PRIMARY KEY,
                usuario_id TEXT NOT NULL,
                tenant_id TEXT NOT NULL,
                token_hash TEXT NOT NULL UNIQUE,
                expira_em_utc TEXT NOT NULL,
                criado_em_utc TEXT NOT NULL,
                revogado_em_utc TEXT NULL
            );
            CREATE INDEX IF NOT EXISTS ix_refresh_user ON refresh_tokens(usuario_id);
            """;
        cmd.ExecuteNonQuery();
    }

    public async Task<IReadOnlyList<RegraAlertaDjen>> ListarAsync(string tenantId, CancellationToken ct = default)
    {
        var list = new List<RegraAlertaDjen>();
        await using var conn = new SqliteConnection(_connectionString);
        await conn.OpenAsync(ct);
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT id, tenant_id, palavra_chave, tribunal_filtro, prioridade, ativa, criado_em_utc
            FROM regras_alerta_djen WHERE tenant_id = $t ORDER BY criado_em_utc DESC;
            """;
        cmd.Parameters.AddWithValue("$t", tenantId.Trim().ToLowerInvariant());
        await using var r = await cmd.ExecuteReaderAsync(ct);
        while (await r.ReadAsync(ct))
        {
            list.Add(new RegraAlertaDjen(
                r.GetString(0),
                r.GetString(1),
                r.GetString(2),
                r.IsDBNull(3) ? null : r.GetString(3),
                r.GetString(4),
                r.GetInt32(5) == 1,
                DateTime.Parse(r.GetString(6)).ToUniversalTime()));
        }
        return list;
    }

    public async Task<RegraAlertaDjen> AdicionarAsync(RegraAlertaDjen regra, CancellationToken ct = default)
    {
        await using var conn = new SqliteConnection(_connectionString);
        await conn.OpenAsync(ct);
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            INSERT INTO regras_alerta_djen (id, tenant_id, palavra_chave, tribunal_filtro, prioridade, ativa, criado_em_utc)
            VALUES ($id, $t, $p, $tf, $pr, $at, $dt);
            """;
        cmd.Parameters.AddWithValue("$id", regra.Id);
        cmd.Parameters.AddWithValue("$t", regra.TenantId.Trim().ToLowerInvariant());
        cmd.Parameters.AddWithValue("$p", regra.PalavraChave.Trim());
        cmd.Parameters.AddWithValue("$tf", string.IsNullOrWhiteSpace(regra.TribunalFiltro) ? DBNull.Value : regra.TribunalFiltro.Trim().ToUpperInvariant());
        cmd.Parameters.AddWithValue("$pr", regra.Prioridade.Trim());
        cmd.Parameters.AddWithValue("$at", regra.Ativa ? 1 : 0);
        cmd.Parameters.AddWithValue("$dt", regra.CriadoEmUtc.ToString("O"));
        await cmd.ExecuteNonQueryAsync(ct);
        return regra;
    }

    public async Task<bool> RemoverAsync(string tenantId, string regraId, CancellationToken ct = default)
    {
        await using var conn = new SqliteConnection(_connectionString);
        await conn.OpenAsync(ct);
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = "DELETE FROM regras_alerta_djen WHERE tenant_id = $t AND id = $id;";
        cmd.Parameters.AddWithValue("$t", tenantId.Trim().ToLowerInvariant());
        cmd.Parameters.AddWithValue("$id", regraId);
        return await cmd.ExecuteNonQueryAsync(ct) > 0;
    }

    public async Task<RefreshTokenRegistro> CriarAsync(
        string usuarioId, string tenantId, string tokenHashSha256, DateTime expiraEmUtc, CancellationToken ct = default)
    {
        var reg = new RefreshTokenRegistro(
            Guid.NewGuid().ToString("N")[..16],
            usuarioId,
            tenantId.Trim().ToLowerInvariant(),
            tokenHashSha256,
            expiraEmUtc.ToUniversalTime(),
            DateTime.UtcNow,
            null);

        await using var conn = new SqliteConnection(_connectionString);
        await conn.OpenAsync(ct);
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            INSERT INTO refresh_tokens (id, usuario_id, tenant_id, token_hash, expira_em_utc, criado_em_utc, revogado_em_utc)
            VALUES ($id, $u, $t, $h, $exp, $c, NULL);
            """;
        cmd.Parameters.AddWithValue("$id", reg.Id);
        cmd.Parameters.AddWithValue("$u", reg.UsuarioId);
        cmd.Parameters.AddWithValue("$t", reg.TenantId);
        cmd.Parameters.AddWithValue("$h", reg.TokenHashSha256);
        cmd.Parameters.AddWithValue("$exp", reg.ExpiraEmUtc.ToString("O"));
        cmd.Parameters.AddWithValue("$c", reg.CriadoEmUtc.ToString("O"));
        await cmd.ExecuteNonQueryAsync(ct);
        return reg;
    }

    public async Task<RefreshTokenRegistro?> ObterAtivoPorHashAsync(string tokenHashSha256, CancellationToken ct = default)
    {
        await using var conn = new SqliteConnection(_connectionString);
        await conn.OpenAsync(ct);
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT id, usuario_id, tenant_id, token_hash, expira_em_utc, criado_em_utc, revogado_em_utc
            FROM refresh_tokens
            WHERE token_hash = $h AND revogado_em_utc IS NULL;
            """;
        cmd.Parameters.AddWithValue("$h", tokenHashSha256);
        await using var r = await cmd.ExecuteReaderAsync(ct);
        if (!await r.ReadAsync(ct)) return null;

        var expira = DateTime.Parse(r.GetString(4)).ToUniversalTime();
        if (expira <= DateTime.UtcNow) return null;

        return new RefreshTokenRegistro(
            r.GetString(0),
            r.GetString(1),
            r.GetString(2),
            r.GetString(3),
            expira,
            DateTime.Parse(r.GetString(5)).ToUniversalTime(),
            r.IsDBNull(6) ? null : DateTime.Parse(r.GetString(6)).ToUniversalTime());
    }

    public async Task<bool> RevogarPorHashAsync(string tokenHashSha256, CancellationToken ct = default)
    {
        await using var conn = new SqliteConnection(_connectionString);
        await conn.OpenAsync(ct);
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = "UPDATE refresh_tokens SET revogado_em_utc = $dt WHERE token_hash = $h AND revogado_em_utc IS NULL;";
        cmd.Parameters.AddWithValue("$dt", DateTime.UtcNow.ToString("O"));
        cmd.Parameters.AddWithValue("$h", tokenHashSha256);
        return await cmd.ExecuteNonQueryAsync(ct) > 0;
    }

    public async Task RevogarTodosDoUsuarioAsync(string usuarioId, CancellationToken ct = default)
    {
        await using var conn = new SqliteConnection(_connectionString);
        await conn.OpenAsync(ct);
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = "UPDATE refresh_tokens SET revogado_em_utc = $dt WHERE usuario_id = $u AND revogado_em_utc IS NULL;";
        cmd.Parameters.AddWithValue("$dt", DateTime.UtcNow.ToString("O"));
        cmd.Parameters.AddWithValue("$u", usuarioId);
        await cmd.ExecuteNonQueryAsync(ct);
    }
}
