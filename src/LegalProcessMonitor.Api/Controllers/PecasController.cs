using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using LegalProcessMonitor.Domain.Entities;
using LegalProcessMonitor.Domain.Interfaces;
using LegalProcessMonitor.Domain.Services;
using LegalProcessMonitor.Infrastructure.Documents;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace LegalProcessMonitor.Api.Controllers;

[ApiController]
[Route("api/pecas")]
public sealed class PecasController : ControllerBase
{
    private const string DocxContentType = "application/vnd.openxmlformats-officedocument.wordprocessingml.document";

    private readonly IGestaoEscritorioRepository _gestao;
    private readonly IProcessoRepository _processos;
    private readonly IWorkspaceRepository _workspaces;
    private readonly IPoloEscritorioRepository _polos;
    private readonly ITenantContext _tenantContext;

    public PecasController(
        IGestaoEscritorioRepository gestao,
        IProcessoRepository processos,
        IWorkspaceRepository workspaces,
        IPoloEscritorioRepository polos,
        ITenantContext tenantContext)
    {
        _gestao = gestao;
        _processos = processos;
        _workspaces = workspaces;
        _polos = polos;
        _tenantContext = tenantContext;
    }

    private static string LimparDigitos(string? valor)
        => string.IsNullOrWhiteSpace(valor) ? string.Empty : new string(valor.Where(char.IsDigit).ToArray());

    [HttpGet("modelos")]
    public ActionResult<IReadOnlyList<ModeloPecaJuridica>> ListarModelos([FromQuery] PoloEscritorio polo = PoloEscritorio.Indefinido)
        => Ok(GeradorPecasService.ListarModelos(polo));

    [HttpGet("diagnostico")]
    public ActionResult<DiagnosticoPoloProcesso> ObterDiagnostico([FromQuery] PoloEscritorio polo = PoloEscritorio.Indefinido)
        => Ok(GeradorPecasService.ObterDiagnosticoPorPolo(polo));

    [HttpGet("polo/{cnj}")]
    public async Task<IActionResult> ObterPoloProcesso(string cnj, CancellationToken ct = default)
    {
        var limpo = LimparDigitos(cnj);
        if (limpo.Length != 20)
            return BadRequest(new ProblemDetails { Status = 400, Title = "CNJ inválido." });

        var polo = await _polos.ObterAsync(_tenantContext.ResolverTenantIdOuPadrao(), limpo, ct);
        return Ok(new { numeroCnjLimpo = limpo, polo, diagnostico = GeradorPecasService.ObterDiagnosticoPorPolo(polo) });
    }

    [HttpPut("polo/{cnj}")]
    public async Task<IActionResult> SalvarPoloProcesso(string cnj, [FromBody] SalvarPoloRequest req, CancellationToken ct = default)
    {
        var limpo = LimparDigitos(cnj);
        if (limpo.Length != 20)
            return BadRequest(new ProblemDetails { Status = 400, Title = "CNJ inválido." });

        await _polos.SalvarAsync(_tenantContext.ResolverTenantIdOuPadrao(), limpo, req.Polo, ct);
        return Ok(new { numeroCnjLimpo = limpo, polo = req.Polo, diagnostico = GeradorPecasService.ObterDiagnosticoPorPolo(req.Polo) });
    }

    [HttpPost("preview")]
    public async Task<ActionResult<PecaGeradaResult>> GerarPreview([FromBody] GerarPecaRequest req, CancellationToken ct = default)
    {
        var peca = await MontarPecaAsync(req, ct);
        if (peca is null)
            return NotFound(new ProblemDetails { Status = 404, Title = "Modelo de peça não encontrado." });
        return Ok(peca);
    }

    [HttpPost("gerar-docx")]
    public async Task<IActionResult> GerarDocx([FromBody] GerarPecaRequest req, CancellationToken ct = default)
    {
        var peca = await MontarPecaAsync(req, ct);
        if (peca is null)
            return NotFound(new ProblemDetails { Status = 404, Title = "Modelo de peça não encontrado." });

        var bytes = OpenXmlPecaExporter.GerarDocx(peca);
        var safeNome = new string(peca.ModeloId.Where(c => char.IsLetterOrDigit(c) || c == '-').ToArray());
        return File(bytes, DocxContentType, $"peca-{safeNome}.docx");
    }

    private async Task<PecaGeradaResult?> MontarPecaAsync(GerarPecaRequest req, CancellationToken ct)
    {
        var tenantId = _tenantContext.ResolverTenantIdOuPadrao();
        ContatoComercial? contato = null;
        if (!string.IsNullOrWhiteSpace(req.ContatoId))
            contato = await _gestao.ObterContatoAsync(tenantId, req.ContatoId, ct);

        Processo? proc = null;
        var cnjLimpo = LimparDigitos(req.NumeroProcesso);
        if (cnjLimpo.Length == 20)
            proc = await _processos.ObterPorNumeroAsync(cnjLimpo, ct);

        var ws = await _workspaces.ObterEstadoWorkspaceAsync(tenantId, ct);
        var oab = ws.Configuracao?.InscricoesOab is { Count: > 0 }
            ? string.Join(", ", ws.Configuracao.InscricoesOab)
            : null;

        return GeradorPecasService.Gerar(req, contato, proc, ws.Configuracao?.NomeEscritorio, oab);
    }
}
