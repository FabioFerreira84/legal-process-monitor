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

    public async Task<ItemWatchlistTenant> SalvarItemWatchlistAsync(ItemWatchlistTenant item, CancellationToken ct = default)
    {
        var tenant = TenantValidador.NormalizarEValidar(item.TenantId);
        await using var conn = new SqliteConnection(_connectionString);
        await conn.OpenAsync(ct);

        await using var cmd = conn.CreateCommand();
        cmd.CommandText = @"
            INSERT INTO workspace_watchlist (tenant_id, numero_processo, classe, orgao_julgador, tribunal, total_movimentacoes, adicionado_em_utc, tem_novidade)
            VALUES ($tenantId, $numero, $classe, $orgao, $tribunal, $totalMovs, $adicionadoEm, $temNovidade)
            ON CONFLICT(tenant_id, numero_processo) DO UPDATE SET
                classe = excluded.classe,
                orgao_julgador = excluded.orgao_julgador,
                tribunal = excluded.tribunal,
                total_movimentacoes = excluded.total_movimentacoes,
                tem_novidade = excluded.tem_novidade;";

        cmd.Parameters.AddWithValue("$tenantId", tenant);
        cmd.Parameters.AddWithValue("$numero", item.NumeroProcesso.Trim());
        cmd.Parameters.AddWithValue("$classe", item.Classe ?? string.Empty);
        cmd.Parameters.AddWithValue("$orgao", item.OrgaoJulgador ?? string.Empty);
        cmd.Parameters.AddWithValue("$tribunal", item.Tribunal ?? "TJSP");
        cmd.Parameters.AddWithValue("$totalMovs", item.TotalMovimentacoesConhecidas);
        cmd.Parameters.AddWithValue("$adicionadoEm", item.AdicionadoEmUtc.ToString("O", CultureInfo.InvariantCulture));
        cmd.Parameters.AddWithValue("$temNovidade", item.TemNovidade ? 1 : 0);

        await cmd.ExecuteNonQueryAsync(ct);
        return item with { TenantId = tenant };
    }

    public async Task<bool> RemoverItemWatchlistAsync(string tenantId, string numeroProcesso, CancellationToken ct = default)
    {
        var tenant = TenantValidador.NormalizarEValidar(tenantId);
        await using var conn = new SqliteConnection(_connectionString);
        await conn.OpenAsync(ct);

        await using var cmd = conn.CreateCommand();
        cmd.CommandText = "DELETE FROM workspace_watchlist WHERE tenant_id = $tenantId AND numero_processo = $numero";
        cmd.Parameters.AddWithValue("$tenantId", tenant);
        cmd.Parameters.AddWithValue("$numero", numeroProcesso.Trim());
        return await cmd.ExecuteNonQueryAsync(ct) > 0;
    }

    public async Task<IReadOnlyList<ItemWatchlistTenant>> ListarWatchlistAsync(string tenantId, CancellationToken ct = default)
    {
        var tenant = TenantValidador.NormalizarEValidar(tenantId);
        var lista = new List<ItemWatchlistTenant>();

        await using var conn = new SqliteConnection(_connectionString);
        await conn.OpenAsync(ct);

        await using var cmd = conn.CreateCommand();
        cmd.CommandText = @"
            SELECT numero_processo, classe, orgao_julgador, tribunal, total_movimentacoes, adicionado_em_utc, tem_novidade
            FROM workspace_watchlist
            WHERE tenant_id = $tenantId
            ORDER BY adicionado_em_utc DESC";
        cmd.Parameters.AddWithValue("$tenantId", tenant);

        await using var reader = await cmd.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            lista.Add(new ItemWatchlistTenant(
                TenantId: tenant,
                NumeroProcesso: reader.GetString(0),
                Classe: reader.GetString(1),
                OrgaoJulgador: reader.GetString(2),
                Tribunal: reader.GetString(3),
                TotalMovimentacoesConhecidas: reader.GetInt32(4),
                AdicionadoEmUtc: DateTime.Parse(reader.GetString(5), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind),
                TemNovidade: reader.GetInt32(6) == 1));
        }

        return lista;
    }

    public async Task<NotaJuizoTenant> SalvarNotaJuizoAsync(NotaJuizoTenant nota, CancellationToken ct = default)
    {
        var tenant = TenantValidador.NormalizarEValidar(nota.TenantId);
        await using var conn = new SqliteConnection(_connectionString);
        await conn.OpenAsync(ct);

        await using var cmd = conn.CreateCommand();
        cmd.CommandText = @"
            INSERT INTO workspace_notas_juizo (tenant_id, chave_unidade, conteudo_nota, atualizado_em_utc)
            VALUES ($tenantId, $chave, $conteudo, $atualizadoEm)
            ON CONFLICT(tenant_id, chave_unidade) DO UPDATE SET
                conteudo_nota = excluded.conteudo_nota,
                atualizado_em_utc = excluded.atualizado_em_utc;";

        cmd.Parameters.AddWithValue("$tenantId", tenant);
        cmd.Parameters.AddWithValue("$chave", nota.ChaveUnidade.Trim());
        cmd.Parameters.AddWithValue("$conteudo", nota.ConteudoNota ?? string.Empty);
        cmd.Parameters.AddWithValue("$atualizadoEm", nota.AtualizadoEmUtc.ToString("O", CultureInfo.InvariantCulture));

        await cmd.ExecuteNonQueryAsync(ct);
        return nota with { TenantId = tenant };
    }

    public async Task<IReadOnlyDictionary<string, string>> ListarNotasJuizoAsync(string tenantId, CancellationToken ct = default)
    {
        var tenant = TenantValidador.NormalizarEValidar(tenantId);
        var dict = new Dictionary<string, string>();

        await using var conn = new SqliteConnection(_connectionString);
        await conn.OpenAsync(ct);

        await using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT chave_unidade, conteudo_nota FROM workspace_notas_juizo WHERE tenant_id = $tenantId";
        cmd.Parameters.AddWithValue("$tenantId", tenant);

        await using var reader = await cmd.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            dict[reader.GetString(0)] = reader.GetString(1);
        }

        return dict;
    }

    public async Task<SuspensaoForenseLocal> AdicionarSuspensaoLocalAsync(SuspensaoForenseLocal suspensao, CancellationToken ct = default)
    {
        var tenant = TenantValidador.NormalizarEValidar(suspensao.TenantId);
        var id = string.IsNullOrWhiteSpace(suspensao.Id) ? Guid.NewGuid().ToString("N") : suspensao.Id.Trim();

        await using var conn = new SqliteConnection(_connectionString);
        await conn.OpenAsync(ct);

        await using var cmd = conn.CreateCommand();
        cmd.CommandText = @"
            INSERT INTO workspace_suspensoes_locais (id, tenant_id, data_iso, descricao, comarca_tribunal, criado_em_utc)
            VALUES ($id, $tenantId, $dataIso, $descricao, $comarca, $criadoEm)
            ON CONFLICT(tenant_id, id) DO UPDATE SET
                data_iso = excluded.data_iso,
                descricao = excluded.descricao,
                comarca_tribunal = excluded.comarca_tribunal;";

        cmd.Parameters.AddWithValue("$id", id);
        cmd.Parameters.AddWithValue("$tenantId", tenant);
        cmd.Parameters.AddWithValue("$dataIso", suspensao.Data.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        cmd.Parameters.AddWithValue("$descricao", suspensao.Descricao.Trim());
        cmd.Parameters.AddWithValue("$comarca", string.IsNullOrWhiteSpace(suspensao.ComarcaOuTribunal) ? "TJSP" : suspensao.ComarcaOuTribunal.Trim());
        cmd.Parameters.AddWithValue("$criadoEm", suspensao.CriadoEmUtc.ToString("O", CultureInfo.InvariantCulture));

        await cmd.ExecuteNonQueryAsync(ct);
        return suspensao with { Id = id, TenantId = tenant };
    }

    public async Task<bool> RemoverSuspensaoLocalAsync(string tenantId, string suspensaoId, CancellationToken ct = default)
    {
        var tenant = TenantValidador.NormalizarEValidar(tenantId);
        await using var conn = new SqliteConnection(_connectionString);
        await conn.OpenAsync(ct);

        await using var cmd = conn.CreateCommand();
        cmd.CommandText = "DELETE FROM workspace_suspensoes_locais WHERE tenant_id = $tenantId AND id = $id";
        cmd.Parameters.AddWithValue("$tenantId", tenant);
        cmd.Parameters.AddWithValue("$id", suspensaoId.Trim());
        return await cmd.ExecuteNonQueryAsync(ct) > 0;
    }

    public async Task<IReadOnlyList<SuspensaoForenseLocal>> ListarSuspensoesLocaisAsync(string tenantId, CancellationToken ct = default)
    {
        var tenant = TenantValidador.NormalizarEValidar(tenantId);
        var lista = new List<SuspensaoForenseLocal>();

        await using var conn = new SqliteConnection(_connectionString);
        await conn.OpenAsync(ct);

        await using var cmd = conn.CreateCommand();
        cmd.CommandText = @"
            SELECT id, data_iso, descricao, comarca_tribunal, criado_em_utc
            FROM workspace_suspensoes_locais
            WHERE tenant_id = $tenantId
            ORDER BY data_iso ASC";
        cmd.Parameters.AddWithValue("$tenantId", tenant);

        await using var reader = await cmd.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            lista.Add(new SuspensaoForenseLocal(
                Id: reader.GetString(0),
                TenantId: tenant,
                Data: DateOnly.ParseExact(reader.GetString(1), "yyyy-MM-dd", CultureInfo.InvariantCulture),
                Descricao: reader.GetString(2),
                ComarcaOuTribunal: reader.GetString(3),
                CriadoEmUtc: DateTime.Parse(reader.GetString(4), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind)));
        }

        return lista;
    }

}
