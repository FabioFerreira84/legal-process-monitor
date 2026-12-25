using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using LegalProcessMonitor.Domain.Entities;
using LegalProcessMonitor.Domain.Interfaces;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace LegalProcessMonitor.Api.Controllers;

[ApiController]
[Route("api/cadastros")]
public sealed class CadastrosOficiaisController : ControllerBase
{
    private readonly IBrasilApiConnector _brasilApi;

    public CadastrosOficiaisController(IBrasilApiConnector brasilApi)
    {
        _brasilApi = brasilApi;
    }

    [HttpGet("cnpj/{cnpj}")]
    [ProducesResponseType(typeof(DadosCnpjOficial), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<DadosCnpjOficial>> ConsultarCnpj(string cnpj, CancellationToken ct = default)
    {
        var digitos = new string((cnpj ?? string.Empty).Where(char.IsDigit).ToArray());
        if (digitos.Length != 14)
        {
            return BadRequest(new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "CNPJ inválido.",
                Detail = "Informe exatamente 14 dígitos numéricos."
            });
        }

        var dados = await _brasilApi.ConsultarCnpjAsync(digitos, ct);
        if (dados is null)
        {
            return NotFound(new ProblemDetails
            {
                Status = StatusCodes.Status404NotFound,
                Title = "CNPJ não encontrado.",
                Detail = "Não localizado na BrasilAPI/Receita Federal ou serviço temporariamente indisponível."
            });
        }

        return Ok(dados);
    }

    [HttpGet("cep/{cep}")]
    [ProducesResponseType(typeof(DadosCepOficial), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<DadosCepOficial>> ConsultarCep(string cep, CancellationToken ct = default)
    {
        var digitos = new string((cep ?? string.Empty).Where(char.IsDigit).ToArray());
        if (digitos.Length != 8)
        {
            return BadRequest(new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "CEP inválido.",
                Detail = "Informe exatamente 8 dígitos numéricos."
            });
        }

        var dados = await _brasilApi.ConsultarCepAsync(digitos, ct);
        if (dados is null)
        {
            return NotFound(new ProblemDetails
            {
                Status = StatusCodes.Status404NotFound,
                Title = "CEP não encontrado.",
                Detail = "Não localizado na BrasilAPI/Correios ou serviço temporariamente indisponível."
            });
        }

        return Ok(dados);
    }
}
