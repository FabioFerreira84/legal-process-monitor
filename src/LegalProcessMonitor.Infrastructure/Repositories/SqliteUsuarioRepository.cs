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
                criado_em_utc TEXT NOT NULL
            );
            CREATE INDEX IF NOT EXISTS idx_usuarios_tenant ON usuarios (tenant_id);
            """;
        cmd.ExecuteNonQuery();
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

    private static UsuarioSistema Map(SqliteDataReader r) => new(
        Id: r.GetString(0),
        TenantId: r.GetString(1),
        Email: r.GetString(2),
        Nome: r.GetString(3),
        Role: r.GetString(4),
        PasswordHash: r.GetString(5),
        CriadoEmUtc: DateTime.Parse(r.GetString(6), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind));
}
