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
    private readonly IJurisprudenciaConnector _connector;

    public JurisprudenciaController(IJurisprudenciaConnector connector)
    {
        _connector = connector;
    }

    [HttpGet("buscar")]
    public async Task<IActionResult> Buscar(
        [FromQuery] string? termo = null,
        [FromQuery] string? tribunal = null,
        [FromQuery] int limite = 10,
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

        var resultado = await _connector.BuscarAsync(termo, tribunal, limite, ct);
        return Ok(resultado);
    }
}
