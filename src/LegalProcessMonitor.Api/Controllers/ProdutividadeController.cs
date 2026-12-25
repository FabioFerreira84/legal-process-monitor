using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Claims;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using LegalProcessMonitor.Domain.Entities;
using LegalProcessMonitor.Domain.Interfaces;
using LegalProcessMonitor.Domain.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace LegalProcessMonitor.Api.Controllers;

[ApiController]
[Route("api/produtividade")]
public sealed class ProdutividadeController : ControllerBase
{
    private readonly IProdutividadeRepository _repo;
    private readonly ITenantContext _tenantContext;

    public ProdutividadeController(IProdutividadeRepository repo, ITenantContext tenantContext)
    {
        _repo = repo;
        _tenantContext = tenantContext;
    }

    private string ResolverUsuario()
        => User.FindFirstValue(ClaimTypes.NameIdentifier)
           ?? User.FindFirstValue("sub")
           ?? "default";

    private string ResolverAutor()
        => User.FindFirstValue(ClaimTypes.Email)
           ?? User.FindFirstValue(ClaimTypes.Name)
           ?? "usuario-workspace";

    private static string LimparDigitos(string valor)
        => new((valor ?? string.Empty).Where(char.IsDigit).ToArray());

    // === #1 Visões / Filtros Salvos ===
    [HttpGet("visoes")]
    public async Task<ActionResult<IReadOnlyList<VisaoSalvaUsuario>>> ListarVisoes(
        [FromQuery] string? modulo = null, CancellationToken ct = default)
    {
        var itens = await _repo.ListarVisoesAsync(_tenantContext.ResolverTenantIdOuPadrao(), ResolverUsuario(), modulo, ct);
        return Ok(itens);
    }

    [HttpPost("visoes")]
    public async Task<ActionResult<VisaoSalvaUsuario>> CriarVisao(
        [FromBody] CriarVisaoSalvaRequest req, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(req.Modulo) || string.IsNullOrWhiteSpace(req.Nome))
            return BadRequest(new ProblemDetails { Status = 400, Title = "Campos obrigatórios.", Detail = "Informe modulo e nome." });

        var visao = new VisaoSalvaUsuario(
            Guid.NewGuid().ToString("N")[..16],
            _tenantContext.ResolverTenantIdOuPadrao(),
            ResolverUsuario(),
            req.Modulo.Trim().ToLowerInvariant(),
            req.Nome.Trim(),
            string.IsNullOrWhiteSpace(req.FiltrosJson) ? "{}" : req.FiltrosJson.Trim(),
            DateTime.UtcNow);

        var salva = await _repo.SalvarVisaoAsync(visao, ct);
        return CreatedAtAction(nameof(ListarVisoes), salva);
    }

    [HttpDelete("visoes/{visaoId}")]
    public async Task<IActionResult> RemoverVisao(string visaoId, CancellationToken ct = default)
    {
        var ok = await _repo.RemoverVisaoAsync(_tenantContext.ResolverTenantIdOuPadrao(), ResolverUsuario(), visaoId, ct);
        return ok ? NoContent() : NotFound();
    }

    // === #4 Checklists por Classe TPU/CNJ ===
    [HttpGet("checklists-tpu")]
    public ActionResult<IReadOnlyList<ChecklistClasseTpu>> ListarChecklistsTpu()
        => Ok(CatalogoChecklistTpu.ListarTodos());

    [HttpGet("checklists-tpu/{codigoClasse:int}")]
    public ActionResult<ChecklistClasseTpu> ObterChecklistPorClasse(int codigoClasse)
    {
        var checklist = CatalogoChecklistTpu.ObterPorClasse(codigoClasse);
        if (checklist is null)
            return NotFound(new ProblemDetails { Status = 404, Title = "Checklist não cadastrado para esta classe TPU." });
        return Ok(checklist);
    }

    // === #6 Notas Internas com Histórico ===
    [HttpGet("processos/{cnj}/notas")]
    public async Task<ActionResult<IReadOnlyList<NotaInternaProcesso>>> ListarNotas(string cnj, CancellationToken ct = default)
    {
        var limpo = LimparDigitos(cnj);
        if (limpo.Length != 20)
            return BadRequest(new ProblemDetails { Status = 400, Title = "CNJ inválido." });
        return Ok(await _repo.ListarNotasProcessoAsync(_tenantContext.ResolverTenantIdOuPadrao(), limpo, ct));
    }

    [HttpPost("processos/{cnj}/notas")]
    public async Task<ActionResult<NotaInternaProcesso>> CriarNota(
        string cnj, [FromBody] SalvarNotaProcessoRequest req, CancellationToken ct = default)
    {
        var limpo = LimparDigitos(cnj);
        if (limpo.Length != 20 || string.IsNullOrWhiteSpace(req.Conteudo))
            return BadRequest(new ProblemDetails { Status = 400, Title = "CNJ e conteúdo são obrigatórios." });

        var nota = await _repo.CriarNotaProcessoAsync(
            _tenantContext.ResolverTenantIdOuPadrao(), limpo, ResolverAutor(), req.Conteudo, ct);
        return CreatedAtAction(nameof(ListarNotas), new { cnj }, nota);
    }

    [HttpPut("notas/{notaId}")]
    public async Task<ActionResult<NotaInternaProcesso>> AtualizarNota(
        string notaId, [FromBody] SalvarNotaProcessoRequest req, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(req.Conteudo))
            return BadRequest(new ProblemDetails { Status = 400, Title = "Conteúdo obrigatório." });

        var nota = await _repo.AtualizarNotaProcessoAsync(
            _tenantContext.ResolverTenantIdOuPadrao(), notaId, ResolverAutor(), req.Conteudo, ct);
        return nota is null ? NotFound() : Ok(nota);
    }

    [HttpGet("notas/{notaId}/historico")]
    public async Task<ActionResult<IReadOnlyList<VersaoNotaHistorico>>> ListarHistoricoNota(
        string notaId, CancellationToken ct = default)
        => Ok(await _repo.ListarHistoricoNotaAsync(_tenantContext.ResolverTenantIdOuPadrao(), notaId, ct));

    // === #8 Exportação .ICS (RFC 5545) com alertas D-2 e D-1 ===
    [HttpGet("processos/{cnj}/exportar-ics")]
    public IActionResult ExportarPrazoIcs(
        string cnj,
        [FromQuery] string? dataMarco = null,
        [FromQuery] int diasUteis = 15,
        [FromQuery] string? tribunal = "TJSP",
        [FromQuery] string? classe = "Prazo Processual",
        [FromQuery] string? orgaoJulgador = null,
        [FromQuery] bool prazoEmDobro = false)
    {
        var safeCnj = new string((cnj ?? string.Empty).Where(c => char.IsDigit(c) || c == '-' || c == '.').ToArray());
        if (string.IsNullOrWhiteSpace(safeCnj))
            return BadRequest(new ProblemDetails { Status = 400, Title = "CNJ inválido." });

        var marco = DateTime.TryParse(dataMarco, out var parsed)
            ? DateOnly.FromDateTime(parsed)
            : DateOnly.FromDateTime(DateTime.Today);

        var dias = Math.Clamp(diasUteis, 1, 180);
        var calc = CalculadoraPrazoForense.Calcular(
            dataMarco: marco,
            diasPrazoBase: dias,
            ehDisponibilizacaoDjen: true,
            prazoEmDobro: prazoEmDobro,
            siglaTribunal: string.IsNullOrWhiteSpace(tribunal) ? "TJSP" : tribunal.Trim());

        var ics = GeradorCalendarioIcs.GerarEventoPrazoFatal(
            safeCnj,
            classe ?? "Prazo Processual",
            orgaoJulgador ?? (tribunal ?? "TJSP"),
            calc);

        return File(Encoding.UTF8.GetBytes(ics), "text/calendar; charset=utf-8", $"prazo-{safeCnj}.ics");
    }
}
