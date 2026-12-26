using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using LegalProcessMonitor.Domain.Entities;
using LegalProcessMonitor.Domain.Interfaces;
using LegalProcessMonitor.Domain.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace LegalProcessMonitor.Api.Controllers;

public sealed partial class WorkspacesController
{
    [HttpPost("tarefas")]
    public async Task<IActionResult> SalvarTarefa([FromBody] SalvarTarefaKanbanRequest req, CancellationToken ct = default)
    {
        try
        {
            var tenant = ResolverTenantId();
            if (string.IsNullOrWhiteSpace(req.Titulo))
            {
                return BadRequest(new { mensagem = "O título da tarefa processual é obrigatório." });
            }

            if (!DateOnly.TryParse(req.PrazoFatalIso, CultureInfo.InvariantCulture, DateTimeStyles.None, out var prazoFatal))
            {
                prazoFatal = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(15));
            }

            var tarefa = new TarefaProcessual(
                Id: string.IsNullOrWhiteSpace(req.Id) ? Guid.NewGuid().ToString("N") : req.Id.Trim(),
                TenantId: tenant,
                NumeroProcesso: string.IsNullOrWhiteSpace(req.NumeroProcesso) ? "N/A" : req.NumeroProcesso.Trim(),
                Titulo: req.Titulo.Trim(),
                Descricao: req.Descricao?.Trim() ?? string.Empty,
                Responsavel: string.IsNullOrWhiteSpace(req.Responsavel) ? "Advogado Responsável" : req.Responsavel.Trim(),
                Coluna: req.Coluna,
                Prioridade: req.Prioridade,
                PrazoFatal: prazoFatal,
                DiasPrazo: req.DiasPrazo <= 0 ? 15 : req.DiasPrazo,
                PrazoEmDobro: req.PrazoEmDobro,
                NumeroProtocolo: string.IsNullOrWhiteSpace(req.NumeroProtocolo) ? null : req.NumeroProtocolo.Trim(),
                CriadoEmUtc: DateTime.UtcNow,
                AtualizadoEmUtc: DateTime.UtcNow);

            var salva = await _workspaceRepository.SalvarTarefaAsync(tarefa, ct);
            return Ok(salva);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { mensagem = ex.Message });
        }
    }

    [HttpDelete("tarefas/{id}")]
    public async Task<IActionResult> RemoverTarefa(string id, CancellationToken ct = default)
    {
        try
        {
            var tenant = ResolverTenantId();
            var removido = await _workspaceRepository.RemoverTarefaAsync(tenant, id, ct);
            return Ok(new { removido });
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { mensagem = ex.Message });
        }
    }

    public sealed record SincronizarRadarRequest(string? OabAdicional = null, bool DispararAlerta = true);

    [HttpPost("radar/sincronizar")]
    public async Task<IActionResult> SincronizarRadarDjen([FromBody] SincronizarRadarRequest? req, CancellationToken ct = default)
    {
        try
        {
            var tenant = ResolverTenantId();
            var estadoAtual = await _workspaceRepository.ObterEstadoWorkspaceAsync(tenant, ct);
            var oabs = estadoAtual.Configuracao.InscricoesOab.ToList();

            if (!string.IsNullOrWhiteSpace(req?.OabAdicional))
            {
                var oabNova = req.OabAdicional.Trim().ToUpperInvariant();
                if (!oabs.Contains(oabNova))
                {
                    oabs.Add(oabNova);
                }
            }

            if (oabs.Count == 0)
            {
                oabs.Add("238470/SP");
            }

            var novosItens = new List<ItemRadarDjen>();
            foreach (var oab in oabs.Take(3))
            {
                var carteira = await _oabScraper.ConsultarProcessosPorOabAsync(oab, ct);
                foreach (var proc in carteira.Processos.Take(25))
                {
                    var dataDisp = DateTime.UtcNow;
                    if (!string.IsNullOrWhiteSpace(proc.DataRecebimento) &&
                        DateTime.TryParseExact(proc.DataRecebimento, new[] { "dd/MM/yyyy", "yyyy-MM-dd" }, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var dtParsed))
                    {
                        dataDisp = dtParsed;
                    }

                    var idDeterministico = $"djen-{Regex.Replace(proc.NumeroCnjFormatado ?? string.Empty, @"\D", "")}-{dataDisp:yyyyMMdd}";
                    novosItens.Add(new ItemRadarDjen(
                        Id: idDeterministico,
                        TenantId: tenant,
                        OabOrigem: oab,
                        NumeroProcesso: proc.NumeroCnjFormatado ?? proc.NumeroCnjLimpo,
                        Tribunal: proc.Tribunal ?? "TJSP",
                        OrgaoJulgador: proc.Vara ?? proc.Foro ?? "Unidade Judiciária",
                        DataDisponibilizacao: dataDisp,
                        TipoComunicacao: proc.Classe ?? "Comunicação Processual DJEN",
                        TeorResumo: proc.UltimaComunicacaoResumo ?? $"Publicação oficial localizada para {proc.NumeroCnjFormatado} ({proc.Papel}).",
                        LinkInteiroTeor: proc.UrlOrigem ?? "https://comunica.pje.jus.br",
                        Lida: false,
                        ConvertidaEmTarefa: false,
                        CapturadoEmUtc: DateTime.UtcNow));
                }
            }

            var inseridos = await _workspaceRepository.SalvarItensRadarLoteAsync(tenant, novosItens, ct);

            var configAtualizada = estadoAtual.Configuracao with
            {
                InscricoesOab = oabs,
                UltimaSincronizacaoUtc = DateTime.UtcNow
            };
            await _workspaceRepository.SalvarConfigRadarAsync(configAtualizada, ct);

            var todosRadar = await _workspaceRepository.ListarItensRadarAsync(tenant, ct);

            ResultadoDisparoAlerta? alertaResultado = null;
            if (req?.DispararAlerta != false)
            {
                alertaResultado = await _alertDispatcher.DispararAlertaRadarAsync(
                    configAtualizada,
                    todosRadar.Take(5).ToList(),
                    ct);
            }

            return Ok(new
            {
                novasPublicacoesInseridas = inseridos,
                totalNoRadar = todosRadar.Count,
                configuracao = configAtualizada,
                itensRadar = todosRadar,
                alerta = alertaResultado
            });
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { mensagem = ex.Message });
        }
    }

    public sealed record ConverterRadarEmTarefaRequest(
        int DiasPrazoBase = 15,
        bool PrazoEmDobro = false,
        string? Responsavel = null);

    [HttpPost("radar/{id}/converter-tarefa")]
    public async Task<IActionResult> ConverterRadarEmTarefa(
        string id,
        [FromBody] ConverterRadarEmTarefaRequest? req,
        CancellationToken ct = default)
    {
        try
        {
            var tenant = ResolverTenantId();
            var itens = await _workspaceRepository.ListarItensRadarAsync(tenant, ct);
            var item = itens.FirstOrDefault(i => i.Id == id);
            if (item is null)
            {
                return NotFound(new { mensagem = "Publicação do Radar DJEN não encontrada neste workspace." });
            }

            var suspensoes = await _workspaceRepository.ListarSuspensoesLocaisAsync(tenant, ct);
            var feriadosLocais = suspensoes.Select(s => new FeriadoOuSuspensao(s.Data, s.Descricao)).ToList();

            var diasBase = req?.DiasPrazoBase is > 0 ? req.DiasPrazoBase : 15;
            var dobro = req?.PrazoEmDobro ?? false;

            var calculo = CalculadoraPrazoForense.Calcular(
                dataMarco: DateOnly.FromDateTime(item.DataDisponibilizacao),
                diasPrazoBase: diasBase,
                ehDisponibilizacaoDjen: true,
                prazoEmDobro: dobro,
                siglaTribunal: item.Tribunal,
                suspensoesLocais: feriadosLocais);

            var tarefa = new TarefaProcessual(
                Id: $"radar-task-{item.Id}",
                TenantId: tenant,
                NumeroProcesso: item.NumeroProcesso,
                Titulo: $"Cumprir Intimação DJEN ({item.TipoComunicacao})",
                Descricao: item.TeorResumo,
                Responsavel: string.IsNullOrWhiteSpace(req?.Responsavel) ? $"OAB {item.OabOrigem}" : req!.Responsavel.Trim(),
                Coluna: StatusTarefaColuna.Intimacao,
                Prioridade: PrioridadeTarefa.Critica,
                PrazoFatal: calculo.DataTermoFatal,
                DiasPrazo: calculo.DiasUteisTotal,
                PrazoEmDobro: dobro,
                NumeroProtocolo: null,
                CriadoEmUtc: DateTime.UtcNow,
                AtualizadoEmUtc: DateTime.UtcNow);

            var tarefaSalva = await _workspaceRepository.SalvarTarefaAsync(tarefa, ct);
            await _workspaceRepository.MarcarItemRadarLidoAsync(tenant, item.Id, convertidaEmTarefa: true, ct);

            return Ok(new
            {
                tarefa = tarefaSalva,
                calculoPrazo = calculo
            });
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { mensagem = ex.Message });
        }
    }

    // =========================================================================
    // BANCO DE TESES JURÍDICAS MULTI-TENANT & MOTOR DE RECOMENDAÇÃO TÁTICA
    // =========================================================================
    public sealed record SalvarTeseJuridicaRequest(
        string? Id,
        string Titulo,
        string AreaDireito,
        List<string>? EventosGatilho,
        string FundamentacaoLegal,
        string PrecedenteChave,
        string ModeloArgumentacao,
        int TotalUsos = 0,
        string? UltimoProcessoAplicado = null);

}
