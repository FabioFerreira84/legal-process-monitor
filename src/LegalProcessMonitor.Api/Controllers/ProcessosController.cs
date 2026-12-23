using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using LegalProcessMonitor.Domain.Entities;
using LegalProcessMonitor.Domain.Interfaces;
using LegalProcessMonitor.Domain.Services;
using LegalProcessMonitor.Domain.ValueObjects;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace LegalProcessMonitor.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class ProcessosController : ControllerBase
{
    private readonly IEnumerable<ITribunalConnector> _connectors;
    private readonly IEnumerable<ITribunalDocumentScraper> _documentScrapers;
    private readonly IDjenComunicacaoConnector _djenConnector;
    private readonly IProcessoRepository _repository;
    private readonly IWorkspaceRepository? _workspaceRepository;
    private readonly ILogger<ProcessosController> _logger;
    private readonly IDossiePdfGenerator? _pdfGenerator;
    private readonly ILegalOpsNotifier? _notifier;

    public ProcessosController(
        IEnumerable<ITribunalConnector> connectors,
        IEnumerable<ITribunalDocumentScraper> documentScrapers,
        IDjenComunicacaoConnector djenConnector,
        IProcessoRepository repository,
        IWorkspaceRepository? workspaceRepository = null,
        ILogger<ProcessosController>? logger = null,
        IDossiePdfGenerator? pdfGenerator = null,
        ILegalOpsNotifier? notifier = null)
    {
        _connectors = connectors;
        _documentScrapers = documentScrapers;
        _djenConnector = djenConnector;
        _repository = repository;
        _workspaceRepository = workspaceRepository;
        _logger = logger ?? NullLogger<ProcessosController>.Instance;
        _pdfGenerator = pdfGenerator;
        _notifier = notifier;
    }

    /// <summary>
    /// Health check rápido para aquecimento silencioso (Cold Start wake-up).
    /// </summary>
    [HttpGet("ping")]
    public IActionResult Ping()
    {
        return Ok(new { status = "online", service = "LegalProcessMonitor.Api", timestamp = DateTime.UtcNow });
    }

    /// <summary>
    /// Calcula o termo fatal de um prazo processual em dias úteis segundo o CPC/2015, Lei 14.759/2023 e Resolução CNJ 455/2022 (DJEN),
    /// considerando também as suspensões locais cadastradas pelo escritório (TenantId).
    /// </summary>
    [HttpGet("calcular-prazo")]
    public async Task<ActionResult<CalculoPrazoForenseResult>> CalcularPrazo(
        [FromQuery] string? dataMarco = null,
        [FromQuery] int diasUteis = 15,
        [FromQuery] bool ehDisponibilizacaoDjen = true,
        [FromQuery] bool prazoEmDobro = false,
        [FromQuery] string tribunal = "TJSP",
        CancellationToken ct = default)
    {
        if (!DateOnly.TryParseExact(dataMarco, new[] { "yyyy-MM-dd", "dd/MM/yyyy" }, CultureInfo.InvariantCulture, DateTimeStyles.None, out var data))
        {
            return Problem(
                statusCode: StatusCodes.Status400BadRequest,
                title: "Parâmetro dataMarco inválido",
                detail: "Formato de data inválido. Utilize YYYY-MM-DD ou DD/MM/YYYY.");
        }

        if (diasUteis is < 1 or > 180)
        {
            return Problem(
                statusCode: StatusCodes.Status400BadRequest,
                title: "Parâmetro diasUteis inválido",
                detail: "O prazo em dias úteis deve estar entre 1 e 180 dias.");
        }

        var (feriadosLocais, erroTenant) = await TentarObterFeriadosLocaisAsync(ct);
        if (erroTenant is not null)
            return erroTenant;

        var resultado = CalculadoraPrazoForense.Calcular(
            dataMarco: data,
            diasPrazoBase: diasUteis,
            ehDisponibilizacaoDjen: ehDisponibilizacaoDjen,
            prazoEmDobro: prazoEmDobro,
            siglaTribunal: tribunal,
            suspensoesLocais: feriadosLocais);

        return Ok(resultado);
    }

    /// <summary>
    /// Exporta o vencimento fatal do prazo em arquivo iCalendar RFC 5545 (.ics) com alarmes D-2 e D-1.
    /// </summary>
    [HttpGet("{numeroProcesso}/exportar-ics")]
    public async Task<IActionResult> ExportarCalendarioIcs(
        string numeroProcesso,
        [FromQuery] string? dataMarco = null,
        [FromQuery] int diasUteis = 15,
        [FromQuery] bool ehDisponibilizacaoDjen = true,
        [FromQuery] bool prazoEmDobro = false,
        [FromQuery] string tribunal = "TJSP",
        [FromQuery] string? classe = null,
        [FromQuery] string? orgaoJulgador = null,
        [FromQuery] string? responsavel = null,
        CancellationToken ct = default)
    {
        if (!DateOnly.TryParseExact(dataMarco, new[] { "yyyy-MM-dd", "dd/MM/yyyy" }, CultureInfo.InvariantCulture, DateTimeStyles.None, out var data))
        {
            return Problem(
                statusCode: StatusCodes.Status400BadRequest,
                title: "Parâmetro dataMarco inválido",
                detail: "Formato de data inválido. Utilize YYYY-MM-DD ou DD/MM/YYYY.");
        }

        if (diasUteis is < 1 or > 180)
        {
            return Problem(
                statusCode: StatusCodes.Status400BadRequest,
                title: "Parâmetro diasUteis inválido",
                detail: "O prazo em dias úteis deve estar entre 1 e 180 dias.");
        }

        var (feriadosLocais, erroTenant) = await TentarObterFeriadosLocaisAsync(ct);
        if (erroTenant is not null)
            return erroTenant;

        var calculo = CalculadoraPrazoForense.Calcular(
            dataMarco: data,
            diasPrazoBase: diasUteis,
            ehDisponibilizacaoDjen: ehDisponibilizacaoDjen,
            prazoEmDobro: prazoEmDobro,
            siglaTribunal: tribunal,
            suspensoesLocais: feriadosLocais);

        var ics = GeradorCalendarioIcs.GerarEventoPrazoFatal(
            numeroProcesso: numeroProcesso,
            classeProcessual: classe ?? "Prazo Processual",
            orgaoJulgador: orgaoJulgador ?? tribunal,
            calculo: calculo,
            responsavel: responsavel);

        var bytes = Encoding.UTF8.GetBytes(ics);
        var nomeArquivo = $"prazo-{numeroProcesso.Replace(".", "").Replace("-", "")}.ics";
        return File(bytes, "text/calendar; charset=utf-8", nomeArquivo);
    }

    /// <summary>
    /// Exporta o dossiê forense e a memória de cálculo de prazo em PDF gerado pelo próprio backend (.NET 9 / QuestPDF).
    /// </summary>
    [HttpGet("{numeroProcesso}/exportar-pdf")]
    public async Task<IActionResult> ExportarDossiePdf(
        string numeroProcesso,
        [FromQuery] string? dataMarco = null,
        [FromQuery] int diasUteis = 15,
        [FromQuery] bool ehDisponibilizacaoDjen = true,
        [FromQuery] bool prazoEmDobro = false,
        [FromQuery] string tribunal = "TJSP",
        [FromQuery] string? classe = null,
        [FromQuery] string? orgaoJulgador = null,
        [FromQuery] string? responsavel = null,
        [FromQuery] string? ultimoAndamento = null,
        CancellationToken ct = default)
    {
        if (_pdfGenerator is null)
            return Problem(statusCode: StatusCodes.Status501NotImplemented, title: "Gerador de PDF não configurado");

        if (diasUteis is < 1 or > 180)
        {
            return Problem(
                statusCode: StatusCodes.Status400BadRequest,
                title: "Parâmetro diasUteis inválido",
                detail: "O prazo em dias úteis deve estar entre 1 e 180 dias.");
        }

        CalculoPrazoForenseResult? calculo = null;
        if (!string.IsNullOrWhiteSpace(dataMarco))
        {
            if (!DateOnly.TryParseExact(dataMarco, new[] { "yyyy-MM-dd", "dd/MM/yyyy" }, CultureInfo.InvariantCulture, DateTimeStyles.None, out var data))
            {
                return Problem(
                    statusCode: StatusCodes.Status400BadRequest,
                    title: "Parâmetro dataMarco inválido",
                    detail: "Formato de data inválido. Utilize YYYY-MM-DD ou DD/MM/YYYY.");
            }

            var (feriadosLocais, erroTenant) = await TentarObterFeriadosLocaisAsync(ct);
            if (erroTenant is not null)
                return erroTenant;

            calculo = CalculadoraPrazoForense.Calcular(
                dataMarco: data,
                diasPrazoBase: diasUteis,
                ehDisponibilizacaoDjen: ehDisponibilizacaoDjen,
                prazoEmDobro: prazoEmDobro,
                siglaTribunal: tribunal,
                suspensoesLocais: feriadosLocais);
        }

        var pdfBytes = _pdfGenerator.GerarDossiePdf(new DossiePdfRequest(
            NumeroProcesso: numeroProcesso,
            ClasseProcessual: string.IsNullOrWhiteSpace(classe) ? "Procedimento Judicial" : classe.Trim(),
            OrgaoJulgador: string.IsNullOrWhiteSpace(orgaoJulgador) ? tribunal : orgaoJulgador.Trim(),
            Tribunal: tribunal,
            Responsavel: string.IsNullOrWhiteSpace(responsavel) ? null : responsavel.Trim(),
            UltimoAndamento: string.IsNullOrWhiteSpace(ultimoAndamento) ? null : ultimoAndamento.Trim(),
            CalculoPrazo: calculo));

        if (_notifier is not null)
        {
            var tenantHeader = Request?.Headers["X-Tenant-Id"].FirstOrDefault();
            var tenant = string.IsNullOrWhiteSpace(tenantHeader) ? "escritorio-ferreira" : tenantHeader.Trim().ToLowerInvariant();
            try
            {
                await _notifier.NotificarTenantAsync(tenant, new LegalOpsEvento(
                    Tipo: "pdf_gerado",
                    TenantId: tenant,
                    Titulo: "Dossiê PDF pronto",
                    Mensagem: $"PDF gerado para o processo {numeroProcesso}.",
                    TimestampUtc: DateTime.UtcNow), ct);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Falha ao notificar geração de PDF via SignalR para {TenantId}", tenant);
            }
        }

        var nomeArquivo = $"dossie-{numeroProcesso.Replace(".", "").Replace("-", "")}.pdf";
        return File(pdfBytes, "application/pdf", nomeArquivo);
    }

    /// <summary>
    /// Consulta um processo pelo número CNJ em formato com ou sem máscara.
    /// Busca primeiro no cache/MongoDB e, caso solicitado ou ausente, sincroniza com DataJud, DJEN/CNJ e tribunal de origem.
    /// </summary>
    [HttpGet("{numeroProcesso}")]
    public async Task<ActionResult<Processo>> ObterProcesso(
        string numeroProcesso,
        [FromQuery] bool forcarAtualizacao = false,
        CancellationToken ct = default)
    {
        if (!NumeroProcessoCnj.TryParse(numeroProcesso, out var cnj) || cnj == null)
        {
            return Problem(
                statusCode: StatusCodes.Status400BadRequest,
                title: "Número CNJ inválido",
                detail: "Número de processo CNJ inválido. O formato deve ser NNNNNNN-DD.AAAA.J.TR.OOOO com dígito verificador módulo 97 válido.");
        }

        if (!forcarAtualizacao)
        {
            var existente = await _repository.ObterPorNumeroAsync(cnj.ApenasDigitos, ct);
            if (existente != null)
                return Ok(existente);
        }

        var conector = ObterConectorParaTribunal(cnj);
        if (conector == null)
        {
            return StatusCode(501, new { erro = $"Nenhum conector disponível para o tribunal '{cnj.SiglaTribunal}'." });
        }

        var processoAtualizado = await conector.ConsultarProcessoAsync(cnj, ct);

        // Enriquece com crawler do tribunal se aplicável (ex: e-SAJ TJSP)
        var scraper = ObterScraperParaTribunal(cnj);
        if (scraper != null)
        {
            processoAtualizado ??= Processo.Criar(cnj);
            await scraper.EnriquecerProcessoAsync(processoAtualizado, cnj, ct);
        }

        // Enriquece sempre com publicações, ementas e partes da API Oficial do DJEN/CNJ (comunicaapi.pje.jus.br)
        processoAtualizado ??= Processo.Criar(cnj);
        await _djenConnector.EnriquecerProcessoAsync(processoAtualizado, cnj, ct);

        if (processoAtualizado.Movimentacoes.Count == 0 && processoAtualizado.DocumentosPublicos.Count == 0)
        {
            return NotFound(new { mensagem = $"Processo '{cnj.NumeroFormatado}' não foi localizado nos índices públicos (DataJud / DJEN / {cnj.SiglaTribunal})." });
        }

        // Metadados objetivos derivados exclusivamente do código CNJ ou do órgão julgador real (sem inventar valores de causa)
        if (string.IsNullOrWhiteSpace(processoAtualizado.Foro))
        {
            processoAtualizado.Foro = cnj.ForoOrigem == "0000"
                ? $"Originário de 2º Grau ({cnj.SiglaTribunal})"
                : $"Unidade / Foro Código CNJ {cnj.ForoOrigem}";
        }

        if (processoAtualizado.Envolvidos == null || processoAtualizado.Envolvidos.Count == 0)
        {
            processoAtualizado.Envolvidos = new List<Envolvido>
            {
                new Envolvido
                {
                    Nome = "Polo Ativo (Omitido na consulta pública - Resolução CNJ nº 334/2020 LGPD)",
                    TipoPolo = "Ativo",
                    Papel = "Polo Ativo",
                    Oab = "Acesso restrito aos autos ou sem publicação no DJEN"
                },
                new Envolvido
                {
                    Nome = "Polo Passivo (Omitido na consulta pública - Resolução CNJ nº 334/2020 LGPD)",
                    TipoPolo = "Passivo",
                    Papel = "Polo Passivo",
                    Oab = "Acesso restrito aos autos ou sem publicação no DJEN"
                }
            };
        }

        await _repository.SalvarOuAtualizarAsync(processoAtualizado, ct);
        return Ok(processoAtualizado);
    }

    /// <summary>
    /// Obtém exclusivamente os documentos e julgamentos públicos capturados do DJEN e tribunal.
    /// </summary>
    [HttpGet("{numeroProcesso}/documentos")]
    public async Task<ActionResult<IReadOnlyList<DocumentoProcessual>>> ObterDocumentos(
        string numeroProcesso,
        CancellationToken ct = default)
    {
        if (!NumeroProcessoCnj.TryParse(numeroProcesso, out var cnj) || cnj == null)
        {
            return BadRequest(new { erro = "Número de processo CNJ inválido." });
        }

        var processo = await _repository.ObterPorNumeroAsync(cnj.ApenasDigitos, ct);
        if (processo != null && processo.DocumentosPublicos.Count > 0)
        {
            return Ok(processo.DocumentosPublicos);
        }

        var procTemp = processo ?? Processo.Criar(cnj);
        var scraper = ObterScraperParaTribunal(cnj);
        if (scraper != null)
        {
            await scraper.EnriquecerProcessoAsync(procTemp, cnj, ct);
        }
        await _djenConnector.EnriquecerProcessoAsync(procTemp, cnj, ct);

        if (processo != null && procTemp.DocumentosPublicos.Count > 0)
        {
            processo.DocumentosPublicos = new List<DocumentoProcessual>(procTemp.DocumentosPublicos);
            await _repository.SalvarOuAtualizarAsync(processo, ct);
        }

        return Ok(procTemp.DocumentosPublicos);
    }

    /// <summary>
    /// Lista os processos recentemente monitorados ou consultados.
    /// </summary>
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<Processo>>> ListarRecentes(
        [FromQuery] int limite = 20,
        CancellationToken ct = default)
    {
        var limiteSeguro = Math.Clamp(limite, 1, 100);
        var processos = await _repository.ListarRecentesAsync(limiteSeguro, ct);
        return Ok(processos);
    }

    private ITribunalConnector? ObterConectorParaTribunal(NumeroProcessoCnj cnj)
    {
        foreach (var connector in _connectors)
        {
            if (connector.SuportaTribunal(cnj))
                return connector;
        }
        return null;
    }

    private ITribunalDocumentScraper? ObterScraperParaTribunal(NumeroProcessoCnj cnj)
    {
        foreach (var scraper in _documentScrapers)
        {
            if (scraper.SuportaTribunal(cnj))
                return scraper;
        }
        return null;
    }

    private async Task<(IReadOnlyList<FeriadoOuSuspensao>? FeriadosLocais, ObjectResult? Erro)> TentarObterFeriadosLocaisAsync(CancellationToken ct)
    {
        if (_workspaceRepository is null)
            return (null, null);

        var headerTenant = Request?.Headers["X-Tenant-Id"].FirstOrDefault();
        var tenant = string.IsNullOrWhiteSpace(headerTenant) ? "escritorio-ferreira" : headerTenant.Trim();

        try
        {
            var suspensoes = await _workspaceRepository.ListarSuspensoesLocaisAsync(tenant, ct);
            var feriados = suspensoes.Select(s => new FeriadoOuSuspensao(s.Data, s.Descricao)).ToList();
            return (feriados, null);
        }
        catch (ArgumentException ex)
        {
            _logger.LogWarning(ex, "TenantId inválido informado ao carregar suspensões locais: {TenantId}", tenant);
            var problema = Problem(
                statusCode: StatusCodes.Status400BadRequest,
                title: "Header X-Tenant-Id inválido",
                detail: ex.Message);
            return (null, problema);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Falha ao carregar suspensões locais para o tenant {TenantId}", tenant);
            throw;
        }
    }
}
