using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using LegalProcessMonitor.Domain.Entities;
using LegalProcessMonitor.Domain.Interfaces;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace LegalProcessMonitor.Api.Controllers;

[ApiController]
[Route("api/processos/{cnj}/tags")]
public sealed partial class ProcessoTagsController : ControllerBase
{
    private readonly IProcessoTagRepository _repository;
    private readonly ITenantContext _tenantContext;

    [GeneratedRegex("^#[0-9a-fA-F]{6}$")]
    private static partial Regex HexColorRegex();

    public ProcessoTagsController(IProcessoTagRepository repository, ITenantContext tenantContext)
    {
        _repository = repository;
        _tenantContext = tenantContext;
    }

    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<ProcessoTag>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<ProcessoTag>>> Listar(string cnj, CancellationToken ct = default)
    {
        var cnjLimpo = LimparDigitos(cnj);
        if (cnjLimpo.Length != 20)
        {
            return BadRequest(new ProblemDetails { Status = 400, Title = "CNJ inválido.", Detail = "Informe 20 dígitos." });
        }

        var tags = await _repository.ListarAsync(_tenantContext.ResolverTenantIdOuPadrao(), cnjLimpo, ct);
        return Ok(tags);
    }

    [HttpPost]
    [ProducesResponseType(typeof(ProcessoTag), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<ProcessoTag>> Adicionar(string cnj, [FromBody] CriarTagRequest request, CancellationToken ct = default)
    {
        var cnjLimpo = LimparDigitos(cnj);
        if (cnjLimpo.Length != 20)
        {
            return BadRequest(new ProblemDetails { Status = 400, Title = "CNJ inválido.", Detail = "Informe 20 dígitos." });
        }

        var nome = (request.Nome ?? string.Empty).Trim();
        if (nome.Length is < 2 or > 32)
        {
            return BadRequest(new ProblemDetails { Status = 400, Title = "Nome inválido.", Detail = "A tag deve ter entre 2 e 32 caracteres." });
        }

        var cor = string.IsNullOrWhiteSpace(request.CorHex) || !HexColorRegex().IsMatch(request.CorHex.Trim())
            ? "#c9a24b"
            : request.CorHex.Trim().ToLowerInvariant();

        var criada = await _repository.AdicionarAsync(_tenantContext.ResolverTenantIdOuPadrao(), cnjLimpo, nome, cor, ct);
        return CreatedAtAction(nameof(Listar), new { cnj }, criada);
    }

    [HttpDelete("{tagId}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Remover(string cnj, string tagId, CancellationToken ct = default)
    {
        var cnjLimpo = LimparDigitos(cnj);
        var removido = await _repository.RemoverAsync(_tenantContext.ResolverTenantIdOuPadrao(), cnjLimpo, tagId, ct);
        return removido ? NoContent() : NotFound();
    }

    private static string LimparDigitos(string valor)
        => new((valor ?? string.Empty).Where(char.IsDigit).ToArray());
}
