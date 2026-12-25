using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using LegalProcessMonitor.Domain.Entities;
using LegalProcessMonitor.Domain.Interfaces;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace LegalProcessMonitor.Api.Controllers;

/// <summary>
/// Consulta assistida estritamente ancorada nas fontes reais do workspace (LGPD / zero alucinação).
/// Toda resposta cita o FonteId e trecho exato; se não houver correspondência, informa explicitamente.
/// </summary>
[ApiController]
[Route("api/assistente")]
public sealed class AssistenteController : ControllerBase
{
    private readonly IWorkspaceRepository _workspaceRepository;
    private readonly IGestaoEscritorioRepository _gestaoRepository;
    private readonly IApiKeyRepository _apiKeyRepository;
    private readonly ITenantContext _tenantContext;

    public AssistenteController(
        IWorkspaceRepository workspaceRepository,
        IGestaoEscritorioRepository gestaoRepository,
        IApiKeyRepository apiKeyRepository,
        ITenantContext tenantContext)
    {
        _workspaceRepository = workspaceRepository;
        _gestaoRepository = gestaoRepository;
        _apiKeyRepository = apiKeyRepository;
        _tenantContext = tenantContext;
    }

    public sealed record ConsultarAssistenteRequest(string Pergunta);

    [HttpPost("consultar")]
    public async Task<IActionResult> Consultar([FromBody] ConsultarAssistenteRequest req, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(req.Pergunta) || req.Pergunta.Trim().Length < 3)
            return Problem(statusCode: StatusCodes.Status400BadRequest, title: "Pergunta inválida", detail: "Informe ao menos 3 caracteres.");

        string tenant;
        var apiKeyHeader = Request.Headers["X-Api-Key"].FirstOrDefault();
        if (!string.IsNullOrWhiteSpace(apiKeyHeader))
        {
            var meta = await _apiKeyRepository.ValidarERegistrarUsoAsync(ApiKeysController.HashKey(apiKeyHeader.Trim()), ct);
            if (meta is null)
                return Problem(statusCode: StatusCodes.Status401Unauthorized, title: "API Key inválida ou revogada");

            tenant = meta.TenantId;
        }
        else
        {
            try
            {
                tenant = _tenantContext.ResolverTenantIdOuPadrao();
            }
            catch (ArgumentException ex)
            {
                return Problem(statusCode: StatusCodes.Status400BadRequest, title: "TenantId inválido", detail: ex.Message);
            }
        }

        var termos = req.Pergunta.Trim().ToLowerInvariant()
            .Split(new[] { ' ', ',', '.', '?', '!', ';', ':' }, StringSplitOptions.RemoveEmptyEntries)
            .Where(t => t.Length >= 3)
            .Distinct()
            .ToArray();

        var citacoes = new List<CitacaoFonte>();
        var estado = await _workspaceRepository.ObterEstadoWorkspaceAsync(tenant, ct);
        var teses = estado.TesesJuridicas ?? Array.Empty<TeseJuridicaTenant>();
        foreach (var tese in teses)
        {
            var blob = $"{tese.Titulo} {tese.AreaDireito} {tese.FundamentacaoLegal} {tese.PrecedenteChave}".ToLowerInvariant();
            if (termos.Any(blob.Contains))
            {
                citacoes.Add(new CitacaoFonte(
                    TipoFonte: "tese",
                    FonteId: tese.Id,
                    Titulo: tese.Titulo,
                    Trecho: $"{tese.FundamentacaoLegal} ({tese.PrecedenteChave})"));
            }
        }

        var contatos = await _gestaoRepository.ListarContatosAsync(tenant, null, ct);
        foreach (var c in contatos)
        {
            var blob = $"{c.Nome} {c.Categoria} {c.NumeroProcessoPrincipal} {c.Observacoes}".ToLowerInvariant();
            if (termos.Any(blob.Contains))
            {
                citacoes.Add(new CitacaoFonte(
                    TipoFonte: c.Tipo == TipoContatoComercial.Cliente ? "cliente" : "fornecedor",
                    FonteId: c.Id,
                    Titulo: c.Nome,
                    Trecho: c.NumeroProcessoPrincipal is not null
                        ? $"Vinculado ao processo {c.NumeroProcessoPrincipal}"
                        : c.Categoria ?? "Contato do workspace"));
            }
        }

        var encontrou = citacoes.Count > 0;
        var resposta = encontrou
            ? $"Foram encontradas {citacoes.Count} fonte(s) verificada(s) no workspace '{tenant}' relacionadas à consulta."
            : "Nenhuma fonte verificada encontrada neste workspace para os termos informados (zero conteúdo inventado).";

        return Ok(new RespostaAssistidaDto(
            Pergunta: req.Pergunta.Trim(),
            EncontrouFontes: encontrou,
            Resposta: resposta,
            Citacoes: citacoes,
            AvisoCompliance: "Consulta restrita exclusivamente aos dados do próprio workspace (isolamento LGPD)."));
    }
}
