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

public sealed partial class SqliteWorkspaceRepository
{
    public async Task<TeseJuridicaTenant> SalvarTeseJuridicaAsync(TeseJuridicaTenant tese, CancellationToken ct = default)
    {
        var tenant = TenantValidador.NormalizarEValidar(tese.TenantId);
        var id = string.IsNullOrWhiteSpace(tese.Id) ? $"tese-{Guid.NewGuid():N}" : tese.Id.Trim();

        await using var conn = new SqliteConnection(_connectionString);
        await conn.OpenAsync(ct);

        await using var cmd = conn.CreateCommand();
        cmd.CommandText = @"
            INSERT INTO workspace_teses_juridicas (
                id, tenant_id, titulo, area_direito, eventos_gatilho_json,
                fundamentacao_legal, precedente_chave, modelo_argumentacao,
                total_usos, ultimo_processo_aplicado, atualizado_em_utc
            )
            VALUES (
                $id, $tenantId, $titulo, $area, $gatilhos,
                $fundamentacao, $precedente, $modelo,
                $totalUsos, $ultimoProc, $atualizadoEm
            )
            ON CONFLICT(tenant_id, id) DO UPDATE SET
                titulo = excluded.titulo,
                area_direito = excluded.area_direito,
                eventos_gatilho_json = excluded.eventos_gatilho_json,
                fundamentacao_legal = excluded.fundamentacao_legal,
                precedente_chave = excluded.precedente_chave,
                modelo_argumentacao = excluded.modelo_argumentacao,
                total_usos = excluded.total_usos,
                ultimo_processo_aplicado = excluded.ultimo_processo_aplicado,
                atualizado_em_utc = excluded.atualizado_em_utc;";

        cmd.Parameters.AddWithValue("$id", id);
        cmd.Parameters.AddWithValue("$tenantId", tenant);
        cmd.Parameters.AddWithValue("$titulo", tese.Titulo.Trim());
        cmd.Parameters.AddWithValue("$area", string.IsNullOrWhiteSpace(tese.AreaDireito) ? "Contencioso Cível" : tese.AreaDireito.Trim());
        cmd.Parameters.AddWithValue("$gatilhos", JsonSerializer.Serialize(tese.EventosGatilho ?? Array.Empty<string>()));
        cmd.Parameters.AddWithValue("$fundamentacao", tese.FundamentacaoLegal ?? string.Empty);
        cmd.Parameters.AddWithValue("$precedente", tese.PrecedenteChave ?? string.Empty);
        cmd.Parameters.AddWithValue("$modelo", tese.ModeloArgumentacao ?? string.Empty);
        cmd.Parameters.AddWithValue("$totalUsos", Math.Max(0, tese.TotalUsos));
        cmd.Parameters.AddWithValue("$ultimoProc", (object?)tese.UltimoProcessoAplicado ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$atualizadoEm", tese.AtualizadoEmUtc.ToString("O", CultureInfo.InvariantCulture));

        await cmd.ExecuteNonQueryAsync(ct);
        return tese with { Id = id, TenantId = tenant };
    }

    public async Task<bool> RemoverTeseJuridicaAsync(string tenantId, string teseId, CancellationToken ct = default)
    {
        var tenant = TenantValidador.NormalizarEValidar(tenantId);
        await using var conn = new SqliteConnection(_connectionString);
        await conn.OpenAsync(ct);

        await using var cmd = conn.CreateCommand();
        cmd.CommandText = "DELETE FROM workspace_teses_juridicas WHERE tenant_id = $tenantId AND id = $id";
        cmd.Parameters.AddWithValue("$tenantId", tenant);
        cmd.Parameters.AddWithValue("$id", teseId.Trim());
        return await cmd.ExecuteNonQueryAsync(ct) > 0;
    }

    public async Task<IReadOnlyList<TeseJuridicaTenant>> ListarTesesJuridicasAsync(string tenantId, CancellationToken ct = default)
    {
        var tenant = TenantValidador.NormalizarEValidar(tenantId);
        var lista = new List<TeseJuridicaTenant>();

        await using var conn = new SqliteConnection(_connectionString);
        await conn.OpenAsync(ct);

        await using var cmd = conn.CreateCommand();
        cmd.CommandText = @"
            SELECT id, titulo, area_direito, eventos_gatilho_json,
                   fundamentacao_legal, precedente_chave, modelo_argumentacao,
                   total_usos, ultimo_processo_aplicado, atualizado_em_utc
            FROM workspace_teses_juridicas
            WHERE tenant_id = $tenantId
            ORDER BY total_usos DESC, atualizado_em_utc DESC";
        cmd.Parameters.AddWithValue("$tenantId", tenant);

        await using var reader = await cmd.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            var gatilhos = JsonSerializer.Deserialize<List<string>>(reader.GetString(3)) ?? new List<string>();
            lista.Add(new TeseJuridicaTenant(
                Id: reader.GetString(0),
                TenantId: tenant,
                Titulo: reader.GetString(1),
                AreaDireito: reader.GetString(2),
                EventosGatilho: gatilhos,
                FundamentacaoLegal: reader.GetString(4),
                PrecedenteChave: reader.GetString(5),
                ModeloArgumentacao: reader.GetString(6),
                TotalUsos: reader.GetInt32(7),
                UltimoProcessoAplicado: reader.IsDBNull(8) ? null : reader.GetString(8),
                AtualizadoEmUtc: DateTime.Parse(reader.GetString(9), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind)));
        }

        return lista;
    }

    public async Task<AplicacaoTeseProcesso> RegistrarAplicacaoTeseAsync(AplicacaoTeseProcesso aplicacao, CancellationToken ct = default)
    {
        var tenant = TenantValidador.NormalizarEValidar(aplicacao.TenantId);
        var id = string.IsNullOrWhiteSpace(aplicacao.Id) ? $"aplic-{Guid.NewGuid():N}" : aplicacao.Id.Trim();

        await using var conn = new SqliteConnection(_connectionString);
        await conn.OpenAsync(ct);

        await using var cmd = conn.CreateCommand();
        cmd.CommandText = @"
            INSERT INTO workspace_teses_aplicadas (
                id, tenant_id, tese_id, titulo_tese, numero_processo,
                evento_contexto, resultado_esperado_obtido, responsavel, aplicada_em_utc
            )
            VALUES (
                $id, $tenantId, $teseId, $tituloTese, $numero,
                $contexto, $resultado, $responsavel, $aplicadaEm
            )
            ON CONFLICT(tenant_id, id) DO UPDATE SET
                resultado_esperado_obtido = excluded.resultado_esperado_obtido;

            UPDATE workspace_teses_juridicas
            SET total_usos = total_usos + 1,
                ultimo_processo_aplicado = $numero,
                atualizado_em_utc = $aplicadaEm
            WHERE tenant_id = $tenantId AND id = $teseId;";

        cmd.Parameters.AddWithValue("$id", id);
        cmd.Parameters.AddWithValue("$tenantId", tenant);
        cmd.Parameters.AddWithValue("$teseId", aplicacao.TeseId.Trim());
        cmd.Parameters.AddWithValue("$tituloTese", aplicacao.TituloTese ?? string.Empty);
        cmd.Parameters.AddWithValue("$numero", aplicacao.NumeroProcesso.Trim());
        cmd.Parameters.AddWithValue("$contexto", aplicacao.EventoContexto ?? string.Empty);
        cmd.Parameters.AddWithValue("$resultado", aplicacao.ResultadoEsperadoOuObtido ?? "Em peticionamento");
        cmd.Parameters.AddWithValue("$responsavel", string.IsNullOrWhiteSpace(aplicacao.Responsavel) ? "Advogado Responsável" : aplicacao.Responsavel.Trim());
        cmd.Parameters.AddWithValue("$aplicadaEm", aplicacao.AplicadaEmUtc.ToString("O", CultureInfo.InvariantCulture));

        await cmd.ExecuteNonQueryAsync(ct);
        return aplicacao with { Id = id, TenantId = tenant };
    }

    public async Task<IReadOnlyList<AplicacaoTeseProcesso>> ListarAplicacoesTesesAsync(string tenantId, string? numeroProcesso = null, CancellationToken ct = default)
    {
        var tenant = TenantValidador.NormalizarEValidar(tenantId);
        var lista = new List<AplicacaoTeseProcesso>();

        await using var conn = new SqliteConnection(_connectionString);
        await conn.OpenAsync(ct);

        await using var cmd = conn.CreateCommand();
        if (string.IsNullOrWhiteSpace(numeroProcesso))
        {
            cmd.CommandText = @"
                SELECT id, tese_id, titulo_tese, numero_processo, evento_contexto,
                       resultado_esperado_obtido, responsavel, aplicada_em_utc
                FROM workspace_teses_aplicadas
                WHERE tenant_id = $tenantId
                ORDER BY aplicada_em_utc DESC";
            cmd.Parameters.AddWithValue("$tenantId", tenant);
        }
        else
        {
            cmd.CommandText = @"
                SELECT id, tese_id, titulo_tese, numero_processo, evento_contexto,
                       resultado_esperado_obtido, responsavel, aplicada_em_utc
                FROM workspace_teses_aplicadas
                WHERE tenant_id = $tenantId AND numero_processo = $numero
                ORDER BY aplicada_em_utc DESC";
            cmd.Parameters.AddWithValue("$tenantId", tenant);
            cmd.Parameters.AddWithValue("$numero", numeroProcesso.Trim());
        }

        await using var reader = await cmd.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            lista.Add(new AplicacaoTeseProcesso(
                Id: reader.GetString(0),
                TenantId: tenant,
                TeseId: reader.GetString(1),
                TituloTese: reader.GetString(2),
                NumeroProcesso: reader.GetString(3),
                EventoContexto: reader.GetString(4),
                ResultadoEsperadoOuObtido: reader.GetString(5),
                Responsavel: reader.GetString(6),
                AplicadaEmUtc: DateTime.Parse(reader.GetString(7), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind)));
        }

        return lista;
    }

}
