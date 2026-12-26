using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using LegalProcessMonitor.Domain.Entities;
using LegalProcessMonitor.Domain.Interfaces;
using LegalProcessMonitor.Domain.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace LegalProcessMonitor.Api.Controllers;

[ApiController]
[Route("api/workspaces")]
public sealed partial class WorkspacesController : ControllerBase
{
    private readonly IWorkspaceRepository _workspaceRepository;
    private readonly IEsajOabScraper _oabScraper;
    private readonly IWebhookAlertDispatcher _alertDispatcher;
    private readonly IProcessoRepository? _processoRepository;
    private readonly IInteligenciaPublicaConnector? _inteligenciaConnector;

    public WorkspacesController(
        IWorkspaceRepository workspaceRepository,
        IEsajOabScraper oabScraper,
        IWebhookAlertDispatcher alertDispatcher,
        IProcessoRepository? processoRepository = null,
        IInteligenciaPublicaConnector? inteligenciaConnector = null)
    {
        _workspaceRepository = workspaceRepository;
        _oabScraper = oabScraper;
        _alertDispatcher = alertDispatcher;
        _processoRepository = processoRepository;
        _inteligenciaConnector = inteligenciaConnector;
    }

    private string ResolverTenantId(string? queryTenantId = null)
    {
        var headerTenant = Request.Headers["X-Tenant-Id"].FirstOrDefault();
        var candidato = !string.IsNullOrWhiteSpace(headerTenant)
            ? headerTenant
            : !string.IsNullOrWhiteSpace(queryTenantId)
                ? queryTenantId
                : "escritorio-ferreira";

        return TenantValidador.NormalizarEValidar(candidato);
    }

    [HttpGet]
    [ProducesResponseType(typeof(EstadoWorkspaceTenant), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> ObterEstado([FromQuery] string? tenantId = null, CancellationToken ct = default)
    {
        try
        {
            var tenant = ResolverTenantId(tenantId);
            var estado = await _workspaceRepository.ObterEstadoWorkspaceAsync(tenant, ct);
            return Ok(estado);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { mensagem = ex.Message });
        }
    }

    public sealed record AtualizarConfigRadarRequest(
        string NomeEscritorio,
        List<string> InscricoesOab,
        string? WebhookUrl,
        string? TelegramBotToken,
        string? TelegramChatId,
        bool Ativo = true);

    [HttpPut("config")]
    public async Task<IActionResult> AtualizarConfig([FromBody] AtualizarConfigRadarRequest req, CancellationToken ct = default)
    {
        try
        {
            var tenant = ResolverTenantId();
            var oabs = (req.InscricoesOab ?? new List<string>())
                .Where(o => !string.IsNullOrWhiteSpace(o))
                .Select(o => o.Trim().ToUpperInvariant())
                .Distinct()
                .ToList();

            var config = new ConfigRadarOab(
                TenantId: tenant,
                NomeEscritorio: string.IsNullOrWhiteSpace(req.NomeEscritorio) ? $"Workspace {tenant}" : req.NomeEscritorio.Trim(),
                InscricoesOab: oabs,
                WebhookUrl: string.IsNullOrWhiteSpace(req.WebhookUrl) ? null : req.WebhookUrl.Trim(),
                TelegramBotToken: string.IsNullOrWhiteSpace(req.TelegramBotToken) ? null : req.TelegramBotToken.Trim(),
                TelegramChatId: string.IsNullOrWhiteSpace(req.TelegramChatId) ? null : req.TelegramChatId.Trim(),
                Ativo: req.Ativo,
                UltimaSincronizacaoUtc: DateTime.UtcNow);

            var salvo = await _workspaceRepository.SalvarConfigRadarAsync(config, ct);
            return Ok(salvo);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { mensagem = ex.Message });
        }
    }

    public sealed record SalvarWatchlistRequest(
        string NumeroProcesso,
        string Classe,
        string OrgaoJulgador,
        string Tribunal,
        int TotalMovimentacoesConhecidas,
        bool TemNovidade = false);
    [HttpGet("partes/ficha-patrimonial")]
    public async Task<IActionResult> ConsultarFichaPatrimonial(
        [FromQuery] string termo,
        [FromQuery] string? comarca = null,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(termo))
        {
            return BadRequest(new { mensagem = "Informe a razão social ou CNPJ da parte processual." });
        }

        if (_inteligenciaConnector is null)
        {
            return StatusCode(503, new { mensagem = "Conector de inteligência pública não configurado." });
        }

        var ficha = await _inteligenciaConnector.ConsultarFichaPatrimonialParteAsync(termo, comarca, ct);
        return Ok(ficha);
    }

    public sealed record SincronizarFeriadosRequest(int Ano = 2026, string SiglaTribunal = "TJSP");

    [HttpPost("suspensoes/sincronizar-oficiais")]
    public async Task<IActionResult> SincronizarFeriadosOficiais(
        [FromBody] SincronizarFeriadosRequest? req,
        CancellationToken ct = default)
    {
        try
        {
            var tenant = ResolverTenantId();
            if (_inteligenciaConnector is null)
            {
                return StatusCode(503, new { mensagem = "Conector de inteligência pública não configurado." });
            }

            var ano = req?.Ano is >= 2024 and <= 2030 ? req.Ano : DateTime.UtcNow.Year;
            var sigla = string.IsNullOrWhiteSpace(req?.SiglaTribunal) ? "TJSP" : req!.SiglaTribunal.Trim().ToUpperInvariant();

            var feriados = await _inteligenciaConnector.ObterFeriadosOficiaisAnoAsync(tenant, ano, sigla, ct);
            foreach (var f in feriados)
            {
                await _workspaceRepository.AdicionarSuspensaoLocalAsync(f, ct);
            }

            var todas = await _workspaceRepository.ListarSuspensoesLocaisAsync(tenant, ct);
            return Ok(new
            {
                sincronizados = feriados.Count,
                suspensoesLocais = todas
            });
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { mensagem = ex.Message });
        }
    }

    // =========================================================================
    // FATIA 7: BACKUP & RESTORE ATÔMICO MULTI-TENANT (CLOUD PERSISTENCE)
    // =========================================================================
    [HttpGet("backup")]
    public async Task<IActionResult> ExportarBackupWorkspace(CancellationToken ct = default)
    {
        try
        {
            var tenant = ResolverTenantId();
            var estado = await _workspaceRepository.ObterEstadoWorkspaceAsync(tenant, ct);
            return Ok(estado);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { mensagem = ex.Message });
        }
    }

    public sealed record RestaurarBackupRequest(
        EstadoWorkspaceTenant Snapshot,
        bool MesclarComExistente = true);

    [HttpPost("restore")]
    public async Task<IActionResult> RestaurarBackupWorkspace(
        [FromBody] RestaurarBackupRequest req,
        CancellationToken ct = default)
    {
        try
        {
            var tenant = ResolverTenantId();
            if (req?.Snapshot is null)
            {
                return BadRequest(new { mensagem = "Payload de snapshot inválido para restauração." });
            }

            var estadoRestaurado = await _workspaceRepository.RestaurarSnapshotWorkspaceAsync(
                tenant,
                req.Snapshot,
                req.MesclarComExistente,
                ct);

            return Ok(estadoRestaurado);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { mensagem = ex.Message });
        }
    }

    // =========================================================================
    // FATIA 8: GERADOR AUTOMÁTICO DE MINUTA / PEÇA PROCESSUAL (.DOC WORD)
    // =========================================================================
    public sealed record GerarMinutaProcessualRequest(
        string TeseId,
        string NumeroProcesso,
        string? ClasseProcessual = null,
        string? AssuntoPrincipal = null,
        string? OrgaoJulgador = null,
        string? PoloAtivo = null,
        string? PoloPassivo = null,
        string? UltimoAndamento = null,
        string? DataDisponibilizacaoIso = null,
        int DiasPrazo = 15);

    [HttpGet("processos/calculo-financeiro")]
    public async Task<IActionResult> CalcularAtualizacaoFinanceiraProcesso(
        [FromQuery] string numeroProcesso,
        [FromQuery] decimal valorOriginal = 157882.05m,
        [FromQuery] string? dataBaseIso = null,
        [FromQuery] string? dataFinalIso = null,
        CancellationToken ct = default)
    {
        if (_inteligenciaConnector is null)
        {
            return StatusCode(503, new { mensagem = "Conector de inteligência pública não configurado." });
        }

        var dtBase = new DateOnly(2025, 4, 1);
        if (!string.IsNullOrWhiteSpace(dataBaseIso) &&
            DateOnly.TryParse(dataBaseIso[..Math.Min(10, dataBaseIso.Length)], CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsedBase))
        {
            dtBase = parsedBase;
        }

        DateOnly? dtFim = null;
        if (!string.IsNullOrWhiteSpace(dataFinalIso) &&
            DateOnly.TryParse(dataFinalIso[..Math.Min(10, dataFinalIso.Length)], CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsedFim))
        {
            dtFim = parsedFim;
        }

        var resultado = await _inteligenciaConnector.CalcularAtualizacaoFinanceiraBacenAsync(
            numeroProcesso ?? "0000000-00.0000.0.00.0000",
            valorOriginal,
            dtBase,
            dtFim,
            ct);

        return Ok(resultado);
    }
}
