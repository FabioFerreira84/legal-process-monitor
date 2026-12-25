using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using LegalProcessMonitor.Domain.Entities;
using LegalProcessMonitor.Domain.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace LegalProcessMonitor.Api.Controllers;

[ApiController]
[Route("api/tpu")]
public sealed class TpuController : ControllerBase
{
    private readonly ITpuCatalogRepository _tpuRepository;

    public TpuController(ITpuCatalogRepository tpuRepository)
    {
        _tpuRepository = tpuRepository;
    }

    /// <summary>
    /// Pesquisa classes, assuntos e movimentos oficiais nas Tabelas Processuais Unificadas (TPU/CNJ).
    /// </summary>
    [HttpGet("buscar")]
    [ProducesResponseType(typeof(ResultadoBuscaTpu), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<ResultadoBuscaTpu>> Buscar(
        [FromQuery] string? termo = null,
        [FromQuery] string? tipo = null,
        [FromQuery] int limite = 20,
        CancellationToken ct = default)
    {
        TipoTabelaTpu? tipoFiltro = null;
        if (!string.IsNullOrWhiteSpace(tipo))
        {
            if (!Enum.TryParse<TipoTabelaTpu>(tipo.Trim(), ignoreCase: true, out var parsed)
                || !Enum.IsDefined(parsed))
            {
                return BadRequest(new ProblemDetails
                {
                    Status = StatusCodes.Status400BadRequest,
                    Title = "Tipo TPU inválido.",
                    Detail = "Use 'Classe', 'Assunto' ou 'Movimento'."
                });
            }
            tipoFiltro = parsed;
        }

        var itens = await _tpuRepository.BuscarAsync(termo, tipoFiltro, limite, ct);
        return Ok(new ResultadoBuscaTpu(
            Termo: string.IsNullOrWhiteSpace(termo) ? null : termo.Trim(),
            Tipo: tipoFiltro,
            TotalEncontrado: itens.Count,
            Itens: itens));
    }

    /// <summary>
    /// Obtém um item oficial da TPU/CNJ pelo seu código numérico.
    /// </summary>
    [HttpGet("{codigo:int}")]
    [ProducesResponseType(typeof(ItemTabelaTpu), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ItemTabelaTpu>> ObterPorCodigo(
        int codigo,
        [FromQuery] TipoTabelaTpu? tipo = null,
        CancellationToken ct = default)
    {
        var item = await _tpuRepository.ObterPorCodigoAsync(codigo, tipo, ct);
        if (item is null)
        {
            return NotFound(new ProblemDetails
            {
                Status = StatusCodes.Status404NotFound,
                Title = "Código TPU não encontrado.",
                Detail = $"Nenhum item TPU localizado para o código {codigo}."
            });
        }

        return Ok(item);
    }

    /// <summary>
    /// Importa ou atualiza em lote itens oficiais das Tabelas Processuais Unificadas (TPU/CNJ).
    /// </summary>
    [HttpPost("importar")]
    [Authorize(Roles = PerfisUsuario.Admin)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> ImportarLote(
        [FromBody] IReadOnlyList<ItemTabelaTpu> itens,
        CancellationToken ct = default)
    {
        if (itens is null || itens.Count == 0)
        {
            return BadRequest(new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "Lista vazia.",
                Detail = "Envie ao menos um item TPU (codigo, tipo, nome)."
            });
        }

        var importados = await _tpuRepository.ImportarLoteAsync(itens, ct);
        var total = await _tpuRepository.ContarAsync(ct: ct);
        return Ok(new { importados, totalCatalogo = total });
    }
}
