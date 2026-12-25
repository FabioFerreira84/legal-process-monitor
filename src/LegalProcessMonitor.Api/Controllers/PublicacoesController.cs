using System;
using LegalProcessMonitor.Domain.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace LegalProcessMonitor.Api.Controllers;

[ApiController]
[Route("api/publicacoes")]
public sealed class PublicacoesController : ControllerBase
{
    public sealed record ClassificarPublicacaoRequest(
        string TextoPublicacao,
        string? DataDisponibilizacao = null,
        string? Tribunal = "TJSP");

    [HttpPost("classificar")]
    [ProducesResponseType(typeof(ResultadoClassificacaoPublicacao), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public ActionResult<ResultadoClassificacaoPublicacao> Classificar([FromBody] ClassificarPublicacaoRequest req)
    {
        if (string.IsNullOrWhiteSpace(req.TextoPublicacao))
        {
            return BadRequest(new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "Texto obrigatório.",
                Detail = "Informe o teor da publicação para classificação."
            });
        }

        DateOnly? data = DateTime.TryParse(req.DataDisponibilizacao, out var dt)
            ? DateOnly.FromDateTime(dt)
            : null;

        var resultado = ClassificadorPublicacaoDjen.Classificar(req.TextoPublicacao, data, req.Tribunal ?? "TJSP");
        return Ok(resultado);
    }
}
