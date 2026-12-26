using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using LegalProcessMonitor.Domain.Entities;
using LegalProcessMonitor.Domain.Interfaces;
using Microsoft.Data.Sqlite;

namespace LegalProcessMonitor.Infrastructure.Repositories;

public sealed class SqliteUsuarioRepository : IUsuarioRepository
{
    private readonly string _connectionString;

    public SqliteUsuarioRepository(string connectionString)
    {
        _connectionString = connectionString ?? throw new ArgumentNullException(nameof(connectionString));
        InicializarBanco();
    }

    private void InicializarBanco()
    {
        using var conn = new SqliteConnection(_connectionString);
        conn.Open();

        using var pragma = conn.CreateCommand();
        pragma.CommandText = "PRAGMA journal_mode=WAL;";
        pragma.ExecuteNonQuery();

        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            CREATE TABLE IF NOT EXISTS usuarios (
                id TEXT PRIMARY KEY,
                tenant_id TEXT NOT NULL,
                email TEXT NOT NULL UNIQUE,
                nome TEXT NOT NULL,
                role TEXT NOT NULL,
                password_hash TEXT NOT NULL,
                email_verificado INTEGER NOT NULL DEFAULT 0,
                criado_em_utc TEXT NOT NULL
            );
            CREATE INDEX IF NOT EXISTS idx_usuarios_tenant ON usuarios (tenant_id);
            CREATE TABLE IF NOT EXISTS auth_action_tokens (
                token_hash TEXT PRIMARY KEY,
                usuario_id TEXT NOT NULL,
                tipo TEXT NOT NULL,
                expira_em_utc TEXT NOT NULL,
                usado INTEGER NOT NULL DEFAULT 0,
                criado_em_utc TEXT NOT NULL
            );
            CREATE INDEX IF NOT EXISTS idx_auth_action_tokens_user ON auth_action_tokens (usuario_id, tipo);
            """;
        cmd.ExecuteNonQuery();

        // Migração aditiva segura para bancos SQLite pré-existentes
        try
        {
            using var alter = conn.CreateCommand();
            alter.CommandText = "ALTER TABLE usuarios ADD COLUMN email_verificado INTEGER NOT NULL DEFAULT 0;";
            alter.ExecuteNonQuery();
        }
        catch (SqliteException ex) when (ex.SqliteErrorCode == 1 && ex.Message.Contains("duplicate column", StringComparison.OrdinalIgnoreCase))
        {
            // Coluna já existe — idempotente
        }
    }

    public async Task<UsuarioSistema?> ObterPorEmailAsync(string email, CancellationToken ct = default)
    {
        var emailNorm = (email ?? string.Empty).Trim().ToLowerInvariant();
        if (string.IsNullOrEmpty(emailNorm)) return null;

        await using var conn = new SqliteConnection(_connectionString);
        await conn.OpenAsync(ct);

        await using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT id, tenant_id, email, nome, role, password_hash, criado_em_utc FROM usuarios WHERE email = @email LIMIT 1;";
        cmd.Parameters.AddWithValue("@email", emailNorm);

        await using var reader = await cmd.ExecuteReaderAsync(ct);
        return await reader.ReadAsync(ct) ? Map(reader) : null;
    }

    public async Task<UsuarioSistema?> ObterPorIdAsync(string id, CancellationToken ct = default)
    {
        await using var conn = new SqliteConnection(_connectionString);
        await conn.OpenAsync(ct);

        await using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT id, tenant_id, email, nome, role, password_hash, criado_em_utc FROM usuarios WHERE id = @id LIMIT 1;";
        cmd.Parameters.AddWithValue("@id", id);

        await using var reader = await cmd.ExecuteReaderAsync(ct);
        return await reader.ReadAsync(ct) ? Map(reader) : null;
    }

    public async Task<IReadOnlyList<UsuarioPublico>> ListarPorTenantAsync(string tenantId, CancellationToken ct = default)
    {
        var tenant = TenantValidador.NormalizarEValidar(tenantId);
        var list = new List<UsuarioPublico>();

        await using var conn = new SqliteConnection(_connectionString);
        await conn.OpenAsync(ct);

        await using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT id, tenant_id, email, nome, role, criado_em_utc FROM usuarios WHERE tenant_id = @tenant ORDER BY nome ASC;";
        cmd.Parameters.AddWithValue("@tenant", tenant);

        await using var reader = await cmd.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            list.Add(new UsuarioPublico(
                Id: reader.GetString(0),
                TenantId: reader.GetString(1),
                Email: reader.GetString(2),
                Nome: reader.GetString(3),
                Role: reader.GetString(4),
                CriadoEmUtc: DateTime.Parse(reader.GetString(5), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind)));
        }

        return list;
    }

    public async Task<UsuarioSistema> CriarAsync(UsuarioSistema usuario, CancellationToken ct = default)
    {
        var tenant = TenantValidador.NormalizarEValidar(usuario.TenantId);
        var email = usuario.Email.Trim().ToLowerInvariant();
        var id = string.IsNullOrWhiteSpace(usuario.Id) ? Guid.NewGuid().ToString("N")[..16] : usuario.Id;
        var criado = usuario.CriadoEmUtc == default ? DateTime.UtcNow : usuario.CriadoEmUtc;
        var salvo = usuario with { Id = id, TenantId = tenant, Email = email, CriadoEmUtc = criado };

        await using var conn = new SqliteConnection(_connectionString);
        await conn.OpenAsync(ct);

        await using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            INSERT INTO usuarios (id, tenant_id, email, nome, role, password_hash, criado_em_utc)
            VALUES (@id, @tenant, @email, @nome, @role, @hash, @criado);
            """;
        cmd.Parameters.AddWithValue("@id", salvo.Id);
        cmd.Parameters.AddWithValue("@tenant", salvo.TenantId);
        cmd.Parameters.AddWithValue("@email", salvo.Email);
        cmd.Parameters.AddWithValue("@nome", salvo.Nome.Trim());
        cmd.Parameters.AddWithValue("@role", salvo.Role);
        cmd.Parameters.AddWithValue("@hash", salvo.PasswordHash);
        cmd.Parameters.AddWithValue("@criado", salvo.CriadoEmUtc.ToString("O", CultureInfo.InvariantCulture));

        await cmd.ExecuteNonQueryAsync(ct);
        return salvo;
    }

    public async Task AtualizarSenhaAsync(string usuarioId, string novoPasswordHash, CancellationToken ct = default)
    {
        await using var conn = new SqliteConnection(_connectionString);
        await conn.OpenAsync(ct);

        await using var cmd = conn.CreateCommand();
        cmd.CommandText = "UPDATE usuarios SET password_hash = @hash WHERE id = @id;";
        cmd.Parameters.AddWithValue("@hash", novoPasswordHash);
        cmd.Parameters.AddWithValue("@id", usuarioId);
        await cmd.ExecuteNonQueryAsync(ct);
    }

    public async Task MarcarEmailVerificadoAsync(string usuarioId, CancellationToken ct = default)
    {
        await using var conn = new SqliteConnection(_connectionString);
        await conn.OpenAsync(ct);

        await using var cmd = conn.CreateCommand();
        cmd.CommandText = "UPDATE usuarios SET email_verificado = 1 WHERE id = @id;";
        cmd.Parameters.AddWithValue("@id", usuarioId);
        await cmd.ExecuteNonQueryAsync(ct);
    }

    public async Task CriarTokenAcaoAsync(string usuarioId, string tipo, string tokenHash, DateTime expiraEmUtc, CancellationToken ct = default)
    {
        await using var conn = new SqliteConnection(_connectionString);
        await conn.OpenAsync(ct);

        await using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            INSERT INTO auth_action_tokens (token_hash, usuario_id, tipo, expira_em_utc, usado, criado_em_utc)
            VALUES (@hash, @userId, @tipo, @exp, 0, @criado);
            """;
        cmd.Parameters.AddWithValue("@hash", tokenHash);
        cmd.Parameters.AddWithValue("@userId", usuarioId);
        cmd.Parameters.AddWithValue("@tipo", tipo);
        cmd.Parameters.AddWithValue("@exp", expiraEmUtc.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture));
        cmd.Parameters.AddWithValue("@criado", DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture));
        await cmd.ExecuteNonQueryAsync(ct);
    }

    public async Task<string?> ConsumirTokenAcaoAsync(string tokenHash, string tipo, CancellationToken ct = default)
    {
        await using var conn = new SqliteConnection(_connectionString);
        await conn.OpenAsync(ct);
        await using var tx = (SqliteTransaction)await conn.BeginTransactionAsync(ct);

        await using var sel = conn.CreateCommand();
        sel.Transaction = tx;
        sel.CommandText = "SELECT usuario_id, expira_em_utc, usado FROM auth_action_tokens WHERE token_hash = @hash AND tipo = @tipo LIMIT 1;";
        sel.Parameters.AddWithValue("@hash", tokenHash);
        sel.Parameters.AddWithValue("@tipo", tipo);

        string? usuarioId = null;
        await using (var reader = await sel.ExecuteReaderAsync(ct))
        {
            if (!await reader.ReadAsync(ct)) return null;
            var exp = DateTime.Parse(reader.GetString(1), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind);
            var usado = reader.GetInt32(2) != 0;
            if (usado || exp < DateTime.UtcNow) return null;
            usuarioId = reader.GetString(0);
        }

        await using var upd = conn.CreateCommand();
        upd.Transaction = tx;
        upd.CommandText = "UPDATE auth_action_tokens SET usado = 1 WHERE token_hash = @hash AND usado = 0;";
        upd.Parameters.AddWithValue("@hash", tokenHash);
        var affected = await upd.ExecuteNonQueryAsync(ct);
        if (affected == 0) return null;

        await tx.CommitAsync(ct);
        return usuarioId;
    }

    private static UsuarioSistema Map(SqliteDataReader r) => new(
        Id: r.GetString(0),
        TenantId: r.GetString(1),
        Email: r.GetString(2),
        Nome: r.GetString(3),
        Role: r.GetString(4),
        PasswordHash: r.GetString(5),
        CriadoEmUtc: DateTime.Parse(r.GetString(6), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind));
}
