using System;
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

    public JurimetriaController(IProcessoRepository processoRepository)
    {
        _processoRepository = processoRepository;
    }

    /// <summary>
    /// Retorna estatísticas descritivas reais de duração processual (média, mediana, mín., máx. e tamanho N da amostra)
    /// calculadas exclusivamente sobre os processos armazenados no repositório.
    /// </summary>
    [HttpGet("duracao")]
    [ProducesResponseType(typeof(RelatorioJurimetriaDuracao), StatusCodes.Status200OK)]
    public async Task<ActionResult<RelatorioJurimetriaDuracao>> ObterDuracao(
        [FromQuery] string? tribunal = null,
        [FromQuery] int limite = 200,
        [FromQuery] int diasParado = 90,
        CancellationToken ct = default)
    {
        var limiteClamped = Math.Clamp(limite, 10, 500);
        var processos = await _processoRepository.ListarRecentesAsync(limiteClamped, ct);
        var relatorio = CalculadoraJurimetriaDuracao.Calcular(processos, tribunal, Math.Clamp(diasParado, 7, 1095));
        return Ok(relatorio);
    }
}
