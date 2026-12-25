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
    private readonly IProcessoRepository _processos;
    private readonly IRelatorioExportador _exportador;
    private readonly ITenantContext _tenantContext;

    public ExportacoesController(
        IGestaoEscritorioRepository gestao,
        IProcessoRepository processos,
        IRelatorioExportador exportador,
        ITenantContext tenantContext)
    {
        _gestao = gestao;
        _processos = processos;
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
    public async Task<IActionResult> ExportarDossieWord(
        string cnj,
        [FromQuery] string? tribunal = null,
        [FromQuery] string? classe = null,
        [FromQuery] string? orgaoJulgador = null,
        [FromQuery] string? ultimoAndamento = null,
        CancellationToken ct = default)
    {
        var safeCnj = new string((cnj ?? string.Empty).Where(ch => char.IsDigit(ch) || ch == '-' || ch == '.').ToArray());
        if (string.IsNullOrWhiteSpace(safeCnj))
        {
            return BadRequest(new ProblemDetails { Status = StatusCodes.Status400BadRequest, Title = "CNJ inválido." });
        }

        // Busca dados reais persistidos no repositório para enriquecer o dossiê editável
        var cnjLimpo = new string(safeCnj.Where(char.IsDigit).ToArray());
        var persistido = cnjLimpo.Length == 20
            ? await _processos.ObterPorNumeroAsync(cnjLimpo, ct)
            : null;

        var ultMov = persistido?.Movimentacoes?.FirstOrDefault();
        var andamentoFinal = !string.IsNullOrWhiteSpace(ultimoAndamento)
            ? ultimoAndamento.Trim()
            : ultMov is not null
                ? $"{ultMov.DataHora:dd/MM/yyyy} — {ultMov.Titulo}: {ultMov.Descricao}"
                : null;

        var req = new DossiePdfRequest(
            NumeroProcesso: persistido?.NumeroCnjFormatado ?? safeCnj,
            Tribunal: !string.IsNullOrWhiteSpace(persistido?.Tribunal) ? persistido.Tribunal : (string.IsNullOrWhiteSpace(tribunal) ? "CNJ" : tribunal.Trim()),
            ClasseProcessual: !string.IsNullOrWhiteSpace(persistido?.Classe) ? persistido.Classe : (string.IsNullOrWhiteSpace(classe) ? "Não informada" : classe.Trim()),
            OrgaoJulgador: !string.IsNullOrWhiteSpace(persistido?.OrgaoJulgador) ? persistido.OrgaoJulgador : (string.IsNullOrWhiteSpace(orgaoJulgador) ? "Não informado" : orgaoJulgador.Trim()),
            Responsavel: persistido?.Relator,
            UltimoAndamento: andamentoFinal,
            CalculoPrazo: null);

        var bytes = _exportador.ExportarDossieWord(req);
        return File(bytes, DocxContentType, $"dossie-{safeCnj}.docx");
    }
}
