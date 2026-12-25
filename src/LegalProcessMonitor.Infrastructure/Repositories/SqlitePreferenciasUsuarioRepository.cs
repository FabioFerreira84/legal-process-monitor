using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using LegalProcessMonitor.Domain.Entities;
using LegalProcessMonitor.Domain.Interfaces;
using Microsoft.Data.Sqlite;

namespace LegalProcessMonitor.Infrastructure.Repositories;

/// <summary>
/// Persistência relacional SQLite (WAL) das preferências de interface por workspace e usuário.
/// </summary>
public sealed class SqlitePreferenciasUsuarioRepository : IPreferenciasUsuarioRepository
{
    private readonly string _connectionString;

    public SqlitePreferenciasUsuarioRepository(string connectionString)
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

            CREATE TABLE IF NOT EXISTS preferencias_usuario (
                tenant_id TEXT NOT NULL,
                usuario_chave TEXT NOT NULL,
                tela_inicial TEXT NOT NULL,
                ordem_menu_json TEXT NOT NULL,
                itens_ocultos_json TEXT NOT NULL,
                atualizado_em_utc TEXT NOT NULL,
                PRIMARY KEY (tenant_id, usuario_chave)
            );
        ";
        cmd.ExecuteNonQuery();
    }

    public async Task<PreferenciasUsuario?> ObterAsync(string tenantId, string usuarioChave, CancellationToken ct = default)
    {
        await using var conn = new SqliteConnection(_connectionString);
        await conn.OpenAsync(ct);

        await using var cmd = conn.CreateCommand();
        cmd.CommandText = @"
            SELECT tela_inicial, ordem_menu_json, itens_ocultos_json, atualizado_em_utc
            FROM preferencias_usuario
            WHERE tenant_id = $tenant AND usuario_chave = $usuario
            LIMIT 1;
        ";
        cmd.Parameters.AddWithValue("$tenant", tenantId);
        cmd.Parameters.AddWithValue("$usuario", usuarioChave);

        await using var reader = await cmd.ExecuteReaderAsync(ct);
        if (!await reader.ReadAsync(ct)) return null;

        var telaInicial = reader.GetString(0);
        var ordem = JsonSerializer.Deserialize<List<string>>(reader.GetString(1)) ?? [];
        var ocultos = JsonSerializer.Deserialize<List<string>>(reader.GetString(2)) ?? [];
        var atualizado = DateTime.TryParse(reader.GetString(3), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var dt)
            ? dt
            : DateTime.UtcNow;

        return new PreferenciasUsuario(tenantId, usuarioChave, telaInicial, ordem, ocultos, atualizado);
    }

    public async Task SalvarAsync(PreferenciasUsuario preferencias, CancellationToken ct = default)
    {
        await using var conn = new SqliteConnection(_connectionString);
        await conn.OpenAsync(ct);

        await using var cmd = conn.CreateCommand();
        cmd.CommandText = @"
            INSERT INTO preferencias_usuario (tenant_id, usuario_chave, tela_inicial, ordem_menu_json, itens_ocultos_json, atualizado_em_utc)
            VALUES ($tenant, $usuario, $tela, $ordem, $ocultos, $atualizado)
            ON CONFLICT(tenant_id, usuario_chave) DO UPDATE SET
                tela_inicial = excluded.tela_inicial,
                ordem_menu_json = excluded.ordem_menu_json,
                itens_ocultos_json = excluded.itens_ocultos_json,
                atualizado_em_utc = excluded.atualizado_em_utc;
        ";
        cmd.Parameters.AddWithValue("$tenant", preferencias.TenantId);
        cmd.Parameters.AddWithValue("$usuario", preferencias.UsuarioChave);
        cmd.Parameters.AddWithValue("$tela", preferencias.TelaInicial);
        cmd.Parameters.AddWithValue("$ordem", JsonSerializer.Serialize(preferencias.OrdemMenuSidebar));
        cmd.Parameters.AddWithValue("$ocultos", JsonSerializer.Serialize(preferencias.ItensMenuOcultos));
        cmd.Parameters.AddWithValue("$atualizado", preferencias.AtualizadoEmUtc.ToString("O", CultureInfo.InvariantCulture));

        await cmd.ExecuteNonQueryAsync(ct);
    }
}
