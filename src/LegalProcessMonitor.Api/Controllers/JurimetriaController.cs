using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using LegalProcessMonitor.Domain.Entities;
using LegalProcessMonitor.Domain.Interfaces;
using LegalProcessMonitor.Domain.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace LegalProcessMonitor.Api.Controllers;

[ApiController]
[Route("api/jurimetria")]
public sealed class JurimetriaController : ControllerBase
{
    private readonly IProcessoRepository _processoRepository;
    private readonly IWorkspaceRepository _workspaceRepository;
    private readonly ITenantContext _tenantContext;

    public JurimetriaController(
        IProcessoRepository processoRepository,
        IWorkspaceRepository workspaceRepository,
        ITenantContext tenantContext)
    {
        _processoRepository = processoRepository;
        _workspaceRepository = workspaceRepository;
        _tenantContext = tenantContext;
    }

    /// <summary>
    /// Retorna estatísticas descritivas reais de duração processual isoladas pelo acervo do tenant atual
    /// (Watchlist + Radar DJEN do escritório), evitando vazamento cross-tenant de processos parados.
    /// </summary>
    [HttpGet("duracao")]
    [ProducesResponseType(typeof(RelatorioJurimetriaDuracao), StatusCodes.Status200OK)]
    public async Task<ActionResult<RelatorioJurimetriaDuracao>> ObterDuracao(
        [FromQuery] string? tribunal = null,
        [FromQuery] int limite = 200,
        [FromQuery] int diasParado = 90,
        CancellationToken ct = default)
    {
        var tenantId = _tenantContext.ResolverTenantIdOuPadrao();
        var limiteClamped = Math.Clamp(limite, 10, 500);

        var watchlist = await _workspaceRepository.ListarWatchlistAsync(tenantId, ct);
        var radar = await _workspaceRepository.ListarItensRadarAsync(tenantId, ct);

        var cnjsDoTenant = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var w in watchlist) cnjsDoTenant.Add(SomenteDigitos(w.NumeroProcesso));
        foreach (var r in radar) cnjsDoTenant.Add(SomenteDigitos(r.NumeroProcesso));
        cnjsDoTenant.Remove(string.Empty);

        var todos = await _processoRepository.ListarRecentesAsync(limiteClamped, ct);
        var filtrados = todos
            .Where(p => cnjsDoTenant.Contains(SomenteDigitos(p.NumeroCnjLimpo ?? p.NumeroCnjFormatado)))
            .ToList();

        var relatorio = CalculadoraJurimetriaDuracao.Calcular(filtrados, tribunal, Math.Clamp(diasParado, 7, 1095));
        return Ok(relatorio);
    }

    private static string SomenteDigitos(string? valor)
        => string.IsNullOrWhiteSpace(valor)
            ? string.Empty
            : new string(valor.Where(char.IsDigit).ToArray());
}
