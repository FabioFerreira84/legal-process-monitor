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

[ApiController]
[Route("api/alertas-djen")]
public sealed class AlertasDjenController : ControllerBase
{
    private readonly IRegraAlertaDjenRepository _regras;
    private readonly ITenantContext _tenantContext;

    public AlertasDjenController(IRegraAlertaDjenRepository regras, ITenantContext tenantContext)
    {
        _regras = regras;
        _tenantContext = tenantContext;
    }

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<RegraAlertaDjen>>> Listar(CancellationToken ct = default)
        => Ok(await _regras.ListarAsync(_tenantContext.ResolverTenantIdOuPadrao(), ct));

    [HttpPost]
    public async Task<ActionResult<RegraAlertaDjen>> Criar(
        [FromBody] CriarRegraAlertaRequest req, CancellationToken ct = default)
    {
        var palavra = (req.PalavraChave ?? string.Empty).Trim();
        if (palavra.Length < 2)
            return BadRequest(new ProblemDetails { Status = 400, Title = "Palavra-chave inválida.", Detail = "Informe ao menos 2 caracteres." });

        var regra = new RegraAlertaDjen(
            Guid.NewGuid().ToString("N")[..16],
            _tenantContext.ResolverTenantIdOuPadrao(),
            palavra,
            string.IsNullOrWhiteSpace(req.TribunalFiltro) ? null : req.TribunalFiltro.Trim().ToUpperInvariant(),
            string.IsNullOrWhiteSpace(req.Prioridade) ? "Alta" : req.Prioridade.Trim(),
            true,
            DateTime.UtcNow);

        var salva = await _regras.AdicionarAsync(regra, ct);
        return CreatedAtAction(nameof(Listar), salva);
    }

    [HttpDelete("{regraId}")]
    public async Task<IActionResult> Remover(string regraId, CancellationToken ct = default)
    {
        var ok = await _regras.RemoverAsync(_tenantContext.ResolverTenantIdOuPadrao(), regraId, ct);
        return ok ? NoContent() : NotFound();
    }

    [HttpPost("testar")]
    public async Task<IActionResult> Testar([FromBody] TestarRegrasAlertaRequest req, CancellationToken ct = default)
    {
        var texto = req.TextoPublicacao ?? string.Empty;
        var tribunal = req.Tribunal?.Trim().ToUpperInvariant();
        var regras = await _regras.ListarAsync(_tenantContext.ResolverTenantIdOuPadrao(), ct);

        var disparadas = regras
            .Where(r => r.Ativa)
            .Where(r => string.IsNullOrWhiteSpace(r.TribunalFiltro) || string.Equals(r.TribunalFiltro, tribunal, StringComparison.OrdinalIgnoreCase))
            .Where(r => texto.Contains(r.PalavraChave, StringComparison.OrdinalIgnoreCase))
            .ToList();

        return Ok(new { totalRegras = regras.Count, totalDisparadas = disparadas.Count, regrasDisparadas = disparadas });
    }
}
