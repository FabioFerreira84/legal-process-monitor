using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using LegalProcessMonitor.Domain.Interfaces;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace LegalProcessMonitor.Api.Controllers;

[ApiController]
[Route("api/jurisprudencia")]
public sealed class JurisprudenciaController : ControllerBase
{
    private readonly IReadOnlyList<IJurisprudenciaConnector> _connectors;

    public JurisprudenciaController(IEnumerable<IJurisprudenciaConnector> connectors)
    {
        _connectors = connectors.ToList();
    }

    [HttpGet("fontes")]
    public IActionResult ListarFontes()
    {
        return Ok(new
        {
            fontes = _connectors.Select(c => c.CodigoFonte).Distinct(StringComparer.OrdinalIgnoreCase).ToList()
        });
    }

    [HttpGet("buscar")]
    public async Task<IActionResult> Buscar(
        [FromQuery] string? termo = null,
        [FromQuery] string? tribunal = null,
        [FromQuery] int limite = 10,
        [FromQuery] string? fonte = null,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(termo) || termo.Trim().Length < 3)
        {
            return Problem(
                statusCode: StatusCodes.Status400BadRequest,
                title: "Termo de busca inválido",
                detail: "Informe ao menos 3 caracteres no parâmetro 'termo'.");
        }

        if (limite is < 1 or > 30)
        {
            return Problem(
                statusCode: StatusCodes.Status400BadRequest,
                title: "Limite inválido",
                detail: "O parâmetro 'limite' deve estar entre 1 e 30.");
        }

        var fonteEscolhida = !string.IsNullOrWhiteSpace(fonte)
            ? fonte.Trim().ToUpperInvariant()
            : (string.Equals(tribunal?.Trim(), "STJ", StringComparison.OrdinalIgnoreCase) ? "STJ" : "DJEN");

        var connector = _connectors.FirstOrDefault(c => string.Equals(c.CodigoFonte, fonteEscolhida, StringComparison.OrdinalIgnoreCase));
        if (connector is null)
        {
            return Problem(
                statusCode: StatusCodes.Status400BadRequest,
                title: "Fonte de jurisprudência inválida",
                detail: $"Fontes disponíveis: {string.Join(", ", _connectors.Select(c => c.CodigoFonte).Distinct(StringComparer.OrdinalIgnoreCase))}.");
        }

        var resultado = await connector.BuscarAsync(termo, tribunal, limite, ct);
        return Ok(resultado);
    }
}
