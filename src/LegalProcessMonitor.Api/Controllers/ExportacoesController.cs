using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using LegalProcessMonitor.Domain.Interfaces;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace LegalProcessMonitor.Api.Controllers;

[ApiController]
[Route("api/exportacoes")]
public sealed class ExportacoesController : ControllerBase
{
    private const string XlsxContentType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";
    private const string DocxContentType = "application/vnd.openxmlformats-officedocument.wordprocessingml.document";

    private readonly IGestaoEscritorioRepository _gestao;
    private readonly IRelatorioExportador _exportador;
    private readonly ITenantContext _tenantContext;

    public ExportacoesController(
        IGestaoEscritorioRepository gestao,
        IRelatorioExportador exportador,
        ITenantContext tenantContext)
    {
        _gestao = gestao;
        _exportador = exportador;
        _tenantContext = tenantContext;
    }

    [HttpGet("contatos.xlsx")]
    public async Task<IActionResult> ExportarContatosExcel(CancellationToken ct = default)
    {
        var tenantId = _tenantContext.ResolverTenantIdOuPadrao();
        var contatos = await _gestao.ListarContatosAsync(tenantId, ct: ct);
        var bytes = _exportador.ExportarContatosExcel(contatos, tenantId);
        return File(bytes, XlsxContentType, $"contatos-{tenantId}.xlsx");
    }

    [HttpGet("financeiro.xlsx")]
    public async Task<IActionResult> ExportarFinanceiroExcel(CancellationToken ct = default)
    {
        var tenantId = _tenantContext.ResolverTenantIdOuPadrao();
        var lancamentos = await _gestao.ListarLancamentosAsync(tenantId, ct: ct);
        var rentabilidade = await _gestao.ObterRentabilidadePorProcessoAsync(tenantId, ct);
        var bytes = _exportador.ExportarFinanceiroExcel(lancamentos, rentabilidade, tenantId);
        return File(bytes, XlsxContentType, $"financeiro-{tenantId}.xlsx");
    }

    [HttpGet("processos/{cnj}/dossie.docx")]
    public IActionResult ExportarDossieWord(
        string cnj,
        [FromQuery] string? tribunal = null,
        [FromQuery] string? classe = null,
        [FromQuery] string? orgaoJulgador = null,
        [FromQuery] string? ultimoAndamento = null)
    {
        var safeCnj = new string((cnj ?? string.Empty).Where(ch => char.IsDigit(ch) || ch == '-' || ch == '.').ToArray());
        if (string.IsNullOrWhiteSpace(safeCnj))
        {
            return BadRequest(new ProblemDetails { Status = StatusCodes.Status400BadRequest, Title = "CNJ inválido." });
        }

        var req = new DossiePdfRequest(
            NumeroProcesso: safeCnj,
            Tribunal: string.IsNullOrWhiteSpace(tribunal) ? "CNJ" : tribunal.Trim(),
            ClasseProcessual: string.IsNullOrWhiteSpace(classe) ? "Não informada" : classe.Trim(),
            OrgaoJulgador: string.IsNullOrWhiteSpace(orgaoJulgador) ? "Não informado" : orgaoJulgador.Trim(),
            Responsavel: null,
            UltimoAndamento: ultimoAndamento,
            CalculoPrazo: null);

        var bytes = _exportador.ExportarDossieWord(req);
        return File(bytes, DocxContentType, $"dossie-{safeCnj}.docx");
    }
}
