using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using LegalProcessMonitor.Domain.Entities;
using LegalProcessMonitor.Domain.Interfaces;
using LegalProcessMonitor.Domain.Services;
using Microsoft.Data.Sqlite;

namespace LegalProcessMonitor.Infrastructure.Repositories;

/// <summary>
/// Repositório append-only com triggers SQLite que bloqueiam UPDATE e DELETE
/// diretamente no banco de dados (defesa em profundidade para auditoria forense).
/// </summary>
public sealed class SqliteAuditoriaPrazoRepository : IAuditoriaPrazoRepository
{
    private readonly string _connectionString;

    public SqliteAuditoriaPrazoRepository(string connectionString)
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

            CREATE TABLE IF NOT EXISTS auditoria_prazos (
                id TEXT PRIMARY KEY,
                tenant_id TEXT NOT NULL,
                numero_processo TEXT NOT NULL,
                conferido_por TEXT NOT NULL,
                timestamp_utc TEXT NOT NULL,
                data_disponibilizacao TEXT NOT NULL,
                data_publicacao TEXT NOT NULL,
                data_inicio_prazo TEXT NOT NULL,
                data_termo_fatal TEXT NOT NULL,
                dias_prazo_base INTEGER NOT NULL,
                prazo_em_dobro INTEGER NOT NULL,
                dias_uteis_total INTEGER NOT NULL,
                sigla_tribunal TEXT NOT NULL,
                base_legal TEXT NOT NULL,
                feriados_json TEXT NOT NULL,
                hash_sha256 TEXT NOT NULL
            );

            CREATE INDEX IF NOT EXISTS idx_auditoria_prazos_tenant_proc
                ON auditoria_prazos (tenant_id, numero_processo, timestamp_utc DESC);

            CREATE TRIGGER IF NOT EXISTS trg_auditoria_prazos_no_update
            BEFORE UPDATE ON auditoria_prazos
            BEGIN
                SELECT RAISE(ABORT, 'auditoria_prazos é append-only: UPDATE não permitido.');
            END;

            CREATE TRIGGER IF NOT EXISTS trg_auditoria_prazos_no_delete
            BEFORE DELETE ON auditoria_prazos
            BEGIN
                SELECT RAISE(ABORT, 'auditoria_prazos é append-only: DELETE não permitido.');
            END;
            """;
        cmd.ExecuteNonQuery();
    }

    public async Task<RegistroAuditoriaPrazo> RegistrarAsync(RegistroAuditoriaPrazo registro, CancellationToken ct = default)
    {
        var tenant = TenantValidador.NormalizarEValidar(registro.TenantId);
        var id = string.IsNullOrWhiteSpace(registro.Id) ? Guid.NewGuid().ToString("N")[..16] : registro.Id;
        var ts = registro.TimestampUtc == default ? DateTime.UtcNow : registro.TimestampUtc.ToUniversalTime();

        var preparado = registro with
        {
            Id = id,
            TenantId = tenant,
            TimestampUtc = ts,
            HashSha256 = string.Empty
        };
        var hash = AuditoriaPrazoHasher.CalcularHash(preparado);
        var final = preparado with { HashSha256 = hash };

        var feriadosJson = JsonSerializer.Serialize(final.FeriadosAplicados);

        await using var conn = new SqliteConnection(_connectionString);
        await conn.OpenAsync(ct);

        await using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            INSERT INTO auditoria_prazos
                (id, tenant_id, numero_processo, conferido_por, timestamp_utc, data_disponibilizacao,
                 data_publicacao, data_inicio_prazo, data_termo_fatal, dias_prazo_base, prazo_em_dobro,
                 dias_uteis_total, sigla_tribunal, base_legal, feriados_json, hash_sha256)
            VALUES
                (@id, @tenant, @proc, @por, @ts, @disp, @pub, @ini, @fatal, @base, @dobro, @total, @trib, @legal, @feriados, @hash);
            """;
        cmd.Parameters.AddWithValue("@id", final.Id);
        cmd.Parameters.AddWithValue("@tenant", final.TenantId);
        cmd.Parameters.AddWithValue("@proc", final.NumeroProcesso);
        cmd.Parameters.AddWithValue("@por", final.ConferidoPor);
        cmd.Parameters.AddWithValue("@ts", final.TimestampUtc.ToString("O", CultureInfo.InvariantCulture));
        cmd.Parameters.AddWithValue("@disp", final.DataDisponibilizacao.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        cmd.Parameters.AddWithValue("@pub", final.DataPublicacao.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        cmd.Parameters.AddWithValue("@ini", final.DataInicioPrazo.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        cmd.Parameters.AddWithValue("@fatal", final.DataTermoFatal.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        cmd.Parameters.AddWithValue("@base", final.DiasPrazoBase);
        cmd.Parameters.AddWithValue("@dobro", final.PrazoEmDobro ? 1 : 0);
        cmd.Parameters.AddWithValue("@total", final.DiasUteisTotal);
        cmd.Parameters.AddWithValue("@trib", final.SiglaTribunal);
        cmd.Parameters.AddWithValue("@legal", final.BaseLegal);
        cmd.Parameters.AddWithValue("@feriados", feriadosJson);
        cmd.Parameters.AddWithValue("@hash", final.HashSha256);

        await cmd.ExecuteNonQueryAsync(ct);
        return final;
    }

    public async Task<IReadOnlyList<RegistroAuditoriaPrazo>> ListarPorProcessoAsync(string tenantId, string numeroProcesso, CancellationToken ct = default)
    {
        var tenant = TenantValidador.NormalizarEValidar(tenantId);
        var list = new List<RegistroAuditoriaPrazo>();

        await using var conn = new SqliteConnection(_connectionString);
        await conn.OpenAsync(ct);

        await using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT id, tenant_id, numero_processo, conferido_por, timestamp_utc, data_disponibilizacao,
                   data_publicacao, data_inicio_prazo, data_termo_fatal, dias_prazo_base, prazo_em_dobro,
                   dias_uteis_total, sigla_tribunal, base_legal, feriados_json, hash_sha256
            FROM auditoria_prazos
            WHERE tenant_id = @tenant AND numero_processo = @proc
            ORDER BY timestamp_utc DESC;
            """;
        cmd.Parameters.AddWithValue("@tenant", tenant);
        cmd.Parameters.AddWithValue("@proc", numeroProcesso.Trim());

        await using var reader = await cmd.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            var feriados = JsonSerializer.Deserialize<List<FeriadoOuSuspensao>>(reader.GetString(14))
                ?? new List<FeriadoOuSuspensao>();

            list.Add(new RegistroAuditoriaPrazo(
                Id: reader.GetString(0),
                TenantId: reader.GetString(1),
                NumeroProcesso: reader.GetString(2),
                ConferidoPor: reader.GetString(3),
                TimestampUtc: DateTime.Parse(reader.GetString(4), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind),
                DataDisponibilizacao: DateOnly.ParseExact(reader.GetString(5), "yyyy-MM-dd", CultureInfo.InvariantCulture),
                DataPublicacao: DateOnly.ParseExact(reader.GetString(6), "yyyy-MM-dd", CultureInfo.InvariantCulture),
                DataInicioPrazo: DateOnly.ParseExact(reader.GetString(7), "yyyy-MM-dd", CultureInfo.InvariantCulture),
                DataTermoFatal: DateOnly.ParseExact(reader.GetString(8), "yyyy-MM-dd", CultureInfo.InvariantCulture),
                DiasPrazoBase: reader.GetInt32(9),
                PrazoEmDobro: reader.GetInt32(10) == 1,
                DiasUteisTotal: reader.GetInt32(11),
                SiglaTribunal: reader.GetString(12),
                BaseLegal: reader.GetString(13),
                FeriadosAplicados: feriados,
                HashSha256: reader.GetString(15)));
        }

        return list;
    }
}
