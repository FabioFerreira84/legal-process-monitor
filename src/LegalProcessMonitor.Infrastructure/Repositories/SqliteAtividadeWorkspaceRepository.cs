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
/// Log append-only de atividades do workspace (protegido por triggers SQLite contra UPDATE/DELETE).
/// </summary>
public sealed class SqliteAtividadeWorkspaceRepository : IAtividadeWorkspaceRepository
{
    private readonly string _connectionString;

    public SqliteAtividadeWorkspaceRepository(string connectionString)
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

            CREATE TABLE IF NOT EXISTS workspace_atividades (
                id TEXT PRIMARY KEY,
                tenant_id TEXT NOT NULL,
                ator TEXT NOT NULL,
                acao TEXT NOT NULL,
                entidade_tipo TEXT NOT NULL,
                entidade_id TEXT NULL,
                detalhes TEXT NULL,
                criado_em_utc TEXT NOT NULL
            );

            CREATE TRIGGER IF NOT EXISTS trg_workspace_atividades_no_update
            BEFORE UPDATE ON workspace_atividades
            BEGIN
                SELECT RAISE(ABORT, 'Log de atividades é append-only.');
            END;

            CREATE TRIGGER IF NOT EXISTS trg_workspace_atividades_no_delete
            BEFORE DELETE ON workspace_atividades
            BEGIN
                SELECT RAISE(ABORT, 'Log de atividades é append-only.');
            END;
        ";
        cmd.ExecuteNonQuery();
    }

    public async Task<EventoAtividadeWorkspace> RegistrarAsync(EventoAtividadeWorkspace evento, CancellationToken ct = default)
    {
        await using var conn = new SqliteConnection(_connectionString);
        await conn.OpenAsync(ct);

        await using var cmd = conn.CreateCommand();
        cmd.CommandText = @"
            INSERT INTO workspace_atividades (id, tenant_id, ator, acao, entidade_tipo, entidade_id, detalhes, criado_em_utc)
            VALUES ($id, $tenant, $ator, $acao, $tipo, $eid, $det, $criado);
        ";
        cmd.Parameters.AddWithValue("$id", evento.Id);
        cmd.Parameters.AddWithValue("$tenant", evento.TenantId);
        cmd.Parameters.AddWithValue("$ator", evento.Ator);
        cmd.Parameters.AddWithValue("$acao", evento.Acao);
        cmd.Parameters.AddWithValue("$tipo", evento.EntidadeTipo);
        cmd.Parameters.AddWithValue("$eid", (object?)evento.EntidadeId ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$det", (object?)evento.Detalhes ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$criado", evento.CriadoEmUtc.ToString("O", CultureInfo.InvariantCulture));
        await cmd.ExecuteNonQueryAsync(ct);

        return evento;
    }

    public async Task<IReadOnlyList<EventoAtividadeWorkspace>> ListarRecentesAsync(string tenantId, int limite = 50, CancellationToken ct = default)
    {
        var limiteClamped = Math.Clamp(limite, 1, 200);
        await using var conn = new SqliteConnection(_connectionString);
        await conn.OpenAsync(ct);

        await using var cmd = conn.CreateCommand();
        cmd.CommandText = @"
            SELECT id, tenant_id, ator, acao, entidade_tipo, entidade_id, detalhes, criado_em_utc
            FROM workspace_atividades
            WHERE tenant_id = $tenant
            ORDER BY criado_em_utc DESC
            LIMIT $limite;
        ";
        cmd.Parameters.AddWithValue("$tenant", tenantId);
        cmd.Parameters.AddWithValue("$limite", limiteClamped);

        var lista = new List<EventoAtividadeWorkspace>();
        await using var reader = await cmd.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            var criado = DateTime.TryParse(reader.GetString(7), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var dt)
                ? dt
                : DateTime.UtcNow;
            lista.Add(new EventoAtividadeWorkspace(
                reader.GetString(0),
                reader.GetString(1),
                reader.GetString(2),
                reader.GetString(3),
                reader.GetString(4),
                reader.IsDBNull(5) ? null : reader.GetString(5),
                reader.IsDBNull(6) ? null : reader.GetString(6),
                criado));
        }

        return lista;
    }
}
