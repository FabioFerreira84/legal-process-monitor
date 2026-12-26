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
    public async Task<TarefaProcessual> SalvarTarefaAsync(TarefaProcessual tarefa, CancellationToken ct = default)
    {
        var tenant = TenantValidador.NormalizarEValidar(tarefa.TenantId);
        var id = string.IsNullOrWhiteSpace(tarefa.Id) ? Guid.NewGuid().ToString("N") : tarefa.Id.Trim();

        await using var conn = new SqliteConnection(_connectionString);
        await conn.OpenAsync(ct);

        await using var cmd = conn.CreateCommand();
        cmd.CommandText = @"
            INSERT INTO workspace_tarefas_kanban (
                id, tenant_id, numero_processo, titulo, descricao, responsavel,
                coluna, prioridade, prazo_fatal_iso, dias_prazo, prazo_em_dobro,
                numero_protocolo, criado_em_utc, atualizado_em_utc
            )
            VALUES (
                $id, $tenantId, $numero, $titulo, $descricao, $responsavel,
                $coluna, $prioridade, $prazoFatal, $diasPrazo, $dobro,
                $protocolo, $criadoEm, $atualizadoEm
            )
            ON CONFLICT(tenant_id, id) DO UPDATE SET
                numero_processo = excluded.numero_processo,
                titulo = excluded.titulo,
                descricao = excluded.descricao,
                responsavel = excluded.responsavel,
                coluna = excluded.coluna,
                prioridade = excluded.prioridade,
                prazo_fatal_iso = excluded.prazo_fatal_iso,
                dias_prazo = excluded.dias_prazo,
                prazo_em_dobro = excluded.prazo_em_dobro,
                numero_protocolo = excluded.numero_protocolo,
                atualizado_em_utc = excluded.atualizado_em_utc;";

        cmd.Parameters.AddWithValue("$id", id);
        cmd.Parameters.AddWithValue("$tenantId", tenant);
        cmd.Parameters.AddWithValue("$numero", tarefa.NumeroProcesso.Trim());
        cmd.Parameters.AddWithValue("$titulo", tarefa.Titulo.Trim());
        cmd.Parameters.AddWithValue("$descricao", tarefa.Descricao ?? string.Empty);
        cmd.Parameters.AddWithValue("$responsavel", string.IsNullOrWhiteSpace(tarefa.Responsavel) ? "Advogado Responsável" : tarefa.Responsavel.Trim());
        cmd.Parameters.AddWithValue("$coluna", (int)tarefa.Coluna);
        cmd.Parameters.AddWithValue("$prioridade", (int)tarefa.Prioridade);
        cmd.Parameters.AddWithValue("$prazoFatal", tarefa.PrazoFatal.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        cmd.Parameters.AddWithValue("$diasPrazo", tarefa.DiasPrazo);
        cmd.Parameters.AddWithValue("$dobro", tarefa.PrazoEmDobro ? 1 : 0);
        cmd.Parameters.AddWithValue("$protocolo", (object?)tarefa.NumeroProtocolo ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$criadoEm", tarefa.CriadoEmUtc.ToString("O", CultureInfo.InvariantCulture));
        cmd.Parameters.AddWithValue("$atualizadoEm", tarefa.AtualizadoEmUtc.ToString("O", CultureInfo.InvariantCulture));

        await cmd.ExecuteNonQueryAsync(ct);
        return tarefa with { Id = id, TenantId = tenant };
    }

    public async Task<bool> RemoverTarefaAsync(string tenantId, string tarefaId, CancellationToken ct = default)
    {
        var tenant = TenantValidador.NormalizarEValidar(tenantId);
        await using var conn = new SqliteConnection(_connectionString);
        await conn.OpenAsync(ct);

        await using var cmd = conn.CreateCommand();
        cmd.CommandText = "DELETE FROM workspace_tarefas_kanban WHERE tenant_id = $tenantId AND id = $id";
        cmd.Parameters.AddWithValue("$tenantId", tenant);
        cmd.Parameters.AddWithValue("$id", tarefaId.Trim());
        return await cmd.ExecuteNonQueryAsync(ct) > 0;
    }

    public async Task<IReadOnlyList<TarefaProcessual>> ListarTarefasAsync(string tenantId, CancellationToken ct = default)
    {
        var tenant = TenantValidador.NormalizarEValidar(tenantId);
        var lista = new List<TarefaProcessual>();

        await using var conn = new SqliteConnection(_connectionString);
        await conn.OpenAsync(ct);

        await using var cmd = conn.CreateCommand();
        cmd.CommandText = @"
            SELECT id, numero_processo, titulo, descricao, responsavel,
                   coluna, prioridade, prazo_fatal_iso, dias_prazo, prazo_em_dobro,
                   numero_protocolo, criado_em_utc, atualizado_em_utc
            FROM workspace_tarefas_kanban
            WHERE tenant_id = $tenantId
            ORDER BY prazo_fatal_iso ASC, prioridade DESC";
        cmd.Parameters.AddWithValue("$tenantId", tenant);

        await using var reader = await cmd.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            lista.Add(new TarefaProcessual(
                Id: reader.GetString(0),
                TenantId: tenant,
                NumeroProcesso: reader.GetString(1),
                Titulo: reader.GetString(2),
                Descricao: reader.GetString(3),
                Responsavel: reader.GetString(4),
                Coluna: (StatusTarefaColuna)reader.GetInt32(5),
                Prioridade: (PrioridadeTarefa)reader.GetInt32(6),
                PrazoFatal: DateOnly.ParseExact(reader.GetString(7), "yyyy-MM-dd", CultureInfo.InvariantCulture),
                DiasPrazo: reader.GetInt32(8),
                PrazoEmDobro: reader.GetInt32(9) == 1,
                NumeroProtocolo: reader.IsDBNull(10) ? null : reader.GetString(10),
                CriadoEmUtc: DateTime.Parse(reader.GetString(11), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind),
                AtualizadoEmUtc: DateTime.Parse(reader.GetString(12), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind)));
        }

        return lista;
    }

    public async Task<int> SalvarItensRadarLoteAsync(string tenantId, IEnumerable<ItemRadarDjen> itens, CancellationToken ct = default)
    {
        var tenant = TenantValidador.NormalizarEValidar(tenantId);
        var inseridos = 0;

        await using var conn = new SqliteConnection(_connectionString);
        await conn.OpenAsync(ct);

        foreach (var item in itens)
        {
            await using var cmd = conn.CreateCommand();
            cmd.CommandText = @"
                INSERT OR IGNORE INTO workspace_radar_djen (
                    id, tenant_id, oab_origem, numero_processo, tribunal, orgao_julgador,
                    data_disponibilizacao_utc, tipo_comunicacao, teor_resumo, link_inteiro_teor,
                    lida, convertida_em_tarefa, capturado_em_utc
                )
                VALUES (
                    $id, $tenantId, $oab, $numero, $tribunal, $orgao,
                    $dataDisp, $tipo, $teor, $link,
                    $lida, $convertida, $capturadoEm
                );";

            cmd.Parameters.AddWithValue("$id", item.Id.Trim());
            cmd.Parameters.AddWithValue("$tenantId", tenant);
            cmd.Parameters.AddWithValue("$oab", item.OabOrigem ?? string.Empty);
            cmd.Parameters.AddWithValue("$numero", item.NumeroProcesso ?? string.Empty);
            cmd.Parameters.AddWithValue("$tribunal", item.Tribunal ?? "TJSP");
            cmd.Parameters.AddWithValue("$orgao", item.OrgaoJulgador ?? string.Empty);
            cmd.Parameters.AddWithValue("$dataDisp", item.DataDisponibilizacao.ToString("O", CultureInfo.InvariantCulture));
            cmd.Parameters.AddWithValue("$tipo", item.TipoComunicacao ?? "Intimação");
            cmd.Parameters.AddWithValue("$teor", item.TeorResumo ?? string.Empty);
            cmd.Parameters.AddWithValue("$link", item.LinkInteiroTeor ?? "https://comunica.pje.jus.br");
            cmd.Parameters.AddWithValue("$lida", item.Lida ? 1 : 0);
            cmd.Parameters.AddWithValue("$convertida", item.ConvertidaEmTarefa ? 1 : 0);
            cmd.Parameters.AddWithValue("$capturadoEm", item.CapturadoEmUtc.ToString("O", CultureInfo.InvariantCulture));

            var rows = await cmd.ExecuteNonQueryAsync(ct);
            if (rows > 0) inseridos++;
        }

        return inseridos;
    }

    public async Task<bool> MarcarItemRadarLidoAsync(string tenantId, string itemId, bool convertidaEmTarefa = false, CancellationToken ct = default)
    {
        var tenant = TenantValidador.NormalizarEValidar(tenantId);
        await using var conn = new SqliteConnection(_connectionString);
        await conn.OpenAsync(ct);

        await using var cmd = conn.CreateCommand();
        cmd.CommandText = @"
            UPDATE workspace_radar_djen
            SET lida = 1,
                convertida_em_tarefa = CASE WHEN $conv = 1 THEN 1 ELSE convertida_em_tarefa END
            WHERE tenant_id = $tenantId AND id = $id";
        cmd.Parameters.AddWithValue("$tenantId", tenant);
        cmd.Parameters.AddWithValue("$id", itemId.Trim());
        cmd.Parameters.AddWithValue("$conv", convertidaEmTarefa ? 1 : 0);
        return await cmd.ExecuteNonQueryAsync(ct) > 0;
    }

    public async Task<IReadOnlyList<ItemRadarDjen>> ListarItensRadarAsync(string tenantId, CancellationToken ct = default)
    {
        var tenant = TenantValidador.NormalizarEValidar(tenantId);
        var lista = new List<ItemRadarDjen>();

        await using var conn = new SqliteConnection(_connectionString);
        await conn.OpenAsync(ct);

        await using var cmd = conn.CreateCommand();
        cmd.CommandText = @"
            SELECT id, oab_origem, numero_processo, tribunal, orgao_julgador,
                   data_disponibilizacao_utc, tipo_comunicacao, teor_resumo, link_inteiro_teor,
                   lida, convertida_em_tarefa, capturado_em_utc
            FROM workspace_radar_djen
            WHERE tenant_id = $tenantId
            ORDER BY data_disponibilizacao_utc DESC";
        cmd.Parameters.AddWithValue("$tenantId", tenant);

        await using var reader = await cmd.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            lista.Add(new ItemRadarDjen(
                Id: reader.GetString(0),
                TenantId: tenant,
                OabOrigem: reader.GetString(1),
                NumeroProcesso: reader.GetString(2),
                Tribunal: reader.GetString(3),
                OrgaoJulgador: reader.GetString(4),
                DataDisponibilizacao: DateTime.Parse(reader.GetString(5), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind),
                TipoComunicacao: reader.GetString(6),
                TeorResumo: reader.GetString(7),
                LinkInteiroTeor: reader.GetString(8),
                Lida: reader.GetInt32(9) == 1,
                ConvertidaEmTarefa: reader.GetInt32(10) == 1,
                CapturadoEmUtc: DateTime.Parse(reader.GetString(11), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind)));
        }

        return lista;
    }

}
