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
    [HttpGet("teses")]
    public async Task<IActionResult> ListarTeses(CancellationToken ct = default)
    {
        try
        {
            var tenant = ResolverTenantId();
            var teses = await _workspaceRepository.ListarTesesJuridicasAsync(tenant, ct);
            var aplicacoes = await _workspaceRepository.ListarAplicacoesTesesAsync(tenant, null, ct);
            return Ok(new { teses, aplicacoes });
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { mensagem = ex.Message });
        }
    }

    [HttpPost("teses")]
    public async Task<IActionResult> SalvarTese([FromBody] SalvarTeseJuridicaRequest req, CancellationToken ct = default)
    {
        try
        {
            var tenant = ResolverTenantId();
            if (string.IsNullOrWhiteSpace(req.Titulo))
            {
                return BadRequest(new { mensagem = "O título da tese jurídica é obrigatório." });
            }

            var gatilhos = (req.EventosGatilho ?? new List<string>())
                .Where(g => !string.IsNullOrWhiteSpace(g))
                .Select(g => g.Trim())
                .Distinct()
                .ToList();

            var tese = new TeseJuridicaTenant(
                Id: string.IsNullOrWhiteSpace(req.Id) ? $"tese-{Guid.NewGuid():N}" : req.Id.Trim(),
                TenantId: tenant,
                Titulo: req.Titulo.Trim(),
                AreaDireito: string.IsNullOrWhiteSpace(req.AreaDireito) ? "Contencioso Cível" : req.AreaDireito.Trim(),
                EventosGatilho: gatilhos,
                FundamentacaoLegal: req.FundamentacaoLegal?.Trim() ?? string.Empty,
                PrecedenteChave: req.PrecedenteChave?.Trim() ?? string.Empty,
                ModeloArgumentacao: req.ModeloArgumentacao?.Trim() ?? string.Empty,
                TotalUsos: Math.Max(0, req.TotalUsos),
                UltimoProcessoAplicado: req.UltimoProcessoAplicado,
                AtualizadoEmUtc: DateTime.UtcNow);

            var salva = await _workspaceRepository.SalvarTeseJuridicaAsync(tese, ct);
            return Ok(salva);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { mensagem = ex.Message });
        }
    }

    [HttpDelete("teses/{id}")]
    public async Task<IActionResult> RemoverTese(string id, CancellationToken ct = default)
    {
        try
        {
            var tenant = ResolverTenantId();
            var removido = await _workspaceRepository.RemoverTeseJuridicaAsync(tenant, id, ct);
            return Ok(new { removido });
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { mensagem = ex.Message });
        }
    }

    public sealed record AplicarTeseProcessoRequest(
        string TeseId,
        string NumeroProcesso,
        string? EventoContexto = null,
        string? ResultadoEsperadoOuObtido = null,
        string? Responsavel = null,
        bool CriarTarefaKanban = false,
        string? PrazoFatalIso = null);

    [HttpPost("teses/aplicar")]
    public async Task<IActionResult> AplicarTeseNoProcesso([FromBody] AplicarTeseProcessoRequest req, CancellationToken ct = default)
    {
        try
        {
            var tenant = ResolverTenantId();
            if (string.IsNullOrWhiteSpace(req.TeseId) || string.IsNullOrWhiteSpace(req.NumeroProcesso))
            {
                return BadRequest(new { mensagem = "Informe a tese (TeseId) e o número do processo (NumeroProcesso)." });
            }

            var teses = await _workspaceRepository.ListarTesesJuridicasAsync(tenant, ct);
            var tese = teses.FirstOrDefault(t => t.Id == req.TeseId);
            var tituloTese = tese?.Titulo ?? req.TeseId;

            var aplicacao = new AplicacaoTeseProcesso(
                Id: $"aplic-{Guid.NewGuid():N}",
                TenantId: tenant,
                TeseId: req.TeseId.Trim(),
                TituloTese: tituloTese,
                NumeroProcesso: req.NumeroProcesso.Trim(),
                EventoContexto: string.IsNullOrWhiteSpace(req.EventoContexto) ? "Aplicação tática em manifestação/recurso" : req.EventoContexto.Trim(),
                ResultadoEsperadoOuObtido: string.IsNullOrWhiteSpace(req.ResultadoEsperadoOuObtido) ? "Tese vinculada à minuta em elaboração" : req.ResultadoEsperadoOuObtido.Trim(),
                Responsavel: string.IsNullOrWhiteSpace(req.Responsavel) ? "Advogado Responsável" : req.Responsavel.Trim(),
                AplicadaEmUtc: DateTime.UtcNow);

            var registrada = await _workspaceRepository.RegistrarAplicacaoTeseAsync(aplicacao, ct);

            TarefaProcessual? tarefaCriada = null;
            if (req.CriarTarefaKanban)
            {
                if (!DateOnly.TryParse(req.PrazoFatalIso, CultureInfo.InvariantCulture, DateTimeStyles.None, out var prazoFatal))
                {
                    prazoFatal = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(15));
                }

                var novaTarefa = new TarefaProcessual(
                    Id: $"tese-task-{Guid.NewGuid():N}",
                    TenantId: tenant,
                    NumeroProcesso: req.NumeroProcesso.Trim(),
                    Titulo: $"Peticionar com Tese: {tituloTese}",
                    Descricao: tese != null
                        ? $"Fundamentação: {tese.FundamentacaoLegal}\nPrecedente: {tese.PrecedenteChave}\n\n{tese.ModeloArgumentacao}"
                        : aplicacao.EventoContexto,
                    Responsavel: aplicacao.Responsavel,
                    Coluna: StatusTarefaColuna.Elaboracao,
                    Prioridade: PrioridadeTarefa.Critica,
                    PrazoFatal: prazoFatal,
                    DiasPrazo: 15,
                    PrazoEmDobro: false,
                    NumeroProtocolo: null,
                    CriadoEmUtc: DateTime.UtcNow,
                    AtualizadoEmUtc: DateTime.UtcNow);

                tarefaCriada = await _workspaceRepository.SalvarTarefaAsync(novaTarefa, ct);
            }

            var tesesAtualizadas = await _workspaceRepository.ListarTesesJuridicasAsync(tenant, ct);
            return Ok(new
            {
                aplicacao = registrada,
                tarefaKanban = tarefaCriada,
                teses = tesesAtualizadas
            });
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { mensagem = ex.Message });
        }
    }

    [HttpGet("teses/recomendar/{numeroProcesso}")]
    public async Task<IActionResult> RecomendarTesesParaProcesso(string numeroProcesso, CancellationToken ct = default)
    {
        try
        {
            var tenant = ResolverTenantId();
            var digitos = Regex.Replace(Uri.UnescapeDataString(numeroProcesso ?? ""), @"\D", "");
            var teses = await _workspaceRepository.ListarTesesJuridicasAsync(tenant, ct);
            var historico = await _workspaceRepository.ListarAplicacoesTesesAsync(tenant, null, ct);

            Processo? processo = null;
            if (_processoRepository != null && !string.IsNullOrWhiteSpace(digitos))
            {
                processo = await _processoRepository.ObterPorNumeroAsync(digitos, ct);
            }

            if (processo is null)
            {
                return NotFound(new { mensagem = "Processo não encontrado no cache para análise de recomendação." });
            }

            var recomendacoes = MotorRecomendacaoTese.RecomendarParaProcesso(processo, teses, historico);
            return Ok(recomendacoes);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { mensagem = ex.Message });
        }
    }

    // =========================================================================
    // FICHA PATRIMONIAL / QSA DA PARTE ADVERSA + FERIADOS AUTOMÁTICOS
    // =========================================================================

    [HttpPost("teses/gerar-minuta")]
    public async Task<IActionResult> GerarMinutaProcessual(
        [FromBody] GerarMinutaProcessualRequest req,
        CancellationToken ct = default)
    {
        try
        {
            var tenant = ResolverTenantId();
            if (string.IsNullOrWhiteSpace(req.TeseId) || string.IsNullOrWhiteSpace(req.NumeroProcesso))
            {
                return BadRequest(new { mensagem = "Informe a tese jurídica (TeseId) e o número do processo (NumeroProcesso)." });
            }

            var estado = await _workspaceRepository.ObterEstadoWorkspaceAsync(tenant, ct);
            var teses = estado.TesesJuridicas ?? await _workspaceRepository.ListarTesesJuridicasAsync(tenant, ct);
            var tese = teses.FirstOrDefault(t => t.Id == req.TeseId) ?? teses.FirstOrDefault();

            if (tese is null)
            {
                return NotFound(new { mensagem = "Tese jurídica não encontrada neste workspace." });
            }

            // Enriquecer com dados reais do processo no repositório caso disponíveis
            var digitos = Regex.Replace(req.NumeroProcesso, @"\D", "");
            Processo? proc = null;
            if (_processoRepository != null && !string.IsNullOrWhiteSpace(digitos))
            {
                proc = await _processoRepository.ObterPorNumeroAsync(digitos, ct);
            }

            var classe = !string.IsNullOrWhiteSpace(req.ClasseProcessual) ? req.ClasseProcessual : proc?.Classe;
            var assunto = !string.IsNullOrWhiteSpace(req.AssuntoPrincipal) ? req.AssuntoPrincipal : proc?.Assunto;
            var orgao = !string.IsNullOrWhiteSpace(req.OrgaoJulgador) ? req.OrgaoJulgador : proc?.OrgaoJulgador;
            var poloAtivo = !string.IsNullOrWhiteSpace(req.PoloAtivo)
                ? req.PoloAtivo
                : proc?.Envolvidos?.FirstOrDefault(p =>
                    (p.TipoPolo ?? "").Contains("Ativo", StringComparison.OrdinalIgnoreCase) ||
                    (p.Papel ?? "").Contains("Agravante", StringComparison.OrdinalIgnoreCase) ||
                    (p.Papel ?? "").Contains("Autor", StringComparison.OrdinalIgnoreCase))?.Nome;
            var poloPassivo = !string.IsNullOrWhiteSpace(req.PoloPassivo)
                ? req.PoloPassivo
                : proc?.Envolvidos?.FirstOrDefault(p =>
                    (p.TipoPolo ?? "").Contains("Passivo", StringComparison.OrdinalIgnoreCase) ||
                    (p.Papel ?? "").Contains("Agravado", StringComparison.OrdinalIgnoreCase) ||
                    (p.Papel ?? "").Contains("Réu", StringComparison.OrdinalIgnoreCase))?.Nome;
            var ultAndamento = !string.IsNullOrWhiteSpace(req.UltimoAndamento)
                ? req.UltimoAndamento
                : proc?.Movimentacoes?.OrderByDescending(m => m.DataHora).FirstOrDefault()?.Descricao;

            DateOnly? dataDisp = null;
            if (!string.IsNullOrWhiteSpace(req.DataDisponibilizacaoIso) &&
                DateOnly.TryParse(req.DataDisponibilizacaoIso[..Math.Min(10, req.DataDisponibilizacaoIso.Length)], CultureInfo.InvariantCulture, DateTimeStyles.None, out var dtParsed))
            {
                dataDisp = dtParsed;
            }
            else if (proc?.Movimentacoes?.Count > 0)
            {
                dataDisp = DateOnly.FromDateTime(proc.Movimentacoes.OrderByDescending(m => m.DataHora).First().DataHora);
            }

            var feriadosLocais = estado.SuspensoesLocais.Select(s => new FeriadoOuSuspensao(s.Data, s.Descricao)).ToList();

            var minuta = GeradorMinutaProcessualService.GerarMinutaContextualizada(
                tenantId: tenant,
                numeroProcesso: req.NumeroProcesso,
                classeProcessual: classe,
                assuntoPrincipal: assunto,
                orgaoJulgador: orgao,
                poloAtivo: poloAtivo,
                poloPassivo: poloPassivo,
                ultimoAndamento: ultAndamento,
                dataDisponibilizacaoDjen: dataDisp,
                diasPrazo: req.DiasPrazo > 0 ? req.DiasPrazo : 15,
                tese: tese,
                configEscritorio: estado.Configuracao,
                suspensoesLocais: feriadosLocais);

            return Ok(minuta);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { mensagem = ex.Message });
        }
    }

    // =========================================================================
    // FATIA 9: CALCULADORA FINANCEIRA & HONORÁRIOS BACEN (LEI 14.905/2024)
    // =========================================================================
}
