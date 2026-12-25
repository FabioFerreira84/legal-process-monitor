using System;
using System.Globalization;
using System.Linq;
using System.Security.Claims;
using System.Threading;
using System.Threading.Tasks;
using LegalProcessMonitor.Domain.Entities;
using LegalProcessMonitor.Domain.Interfaces;
using LegalProcessMonitor.Domain.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace LegalProcessMonitor.Api.Controllers;

[ApiController]
[Route("api/auditoria-prazos")]
public sealed class AuditoriaPrazosController : ControllerBase
{
    private readonly IAuditoriaPrazoRepository _auditoriaRepository;
    private readonly IWorkspaceRepository _workspaceRepository;
    private readonly ITenantContext _tenantContext;

    public AuditoriaPrazosController(
        IAuditoriaPrazoRepository auditoriaRepository,
        IWorkspaceRepository workspaceRepository,
        ITenantContext tenantContext)
    {
        _auditoriaRepository = auditoriaRepository;
        _workspaceRepository = workspaceRepository;
        _tenantContext = tenantContext;
    }

    public sealed record RegistrarConferenciaRequest(
        string NumeroProcesso,
        string DataMarcoIso,
        int DiasUteis = 15,
        bool EhDisponibilizacaoDjen = true,
        bool PrazoEmDobro = false,
        string Tribunal = "TJSP",
        string? ConferidoPor = null);

    [HttpPost]
    public async Task<IActionResult> RegistrarConferencia([FromBody] RegistrarConferenciaRequest req, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(req.NumeroProcesso))
            return Problem(statusCode: StatusCodes.Status400BadRequest, title: "Número do processo obrigatório");

        if (!DateOnly.TryParseExact(req.DataMarcoIso, new[] { "yyyy-MM-dd", "dd/MM/yyyy" }, CultureInfo.InvariantCulture, DateTimeStyles.None, out var dataMarco))
            return Problem(statusCode: StatusCodes.Status400BadRequest, title: "Data marco inválida", detail: "Utilize YYYY-MM-DD ou DD/MM/YYYY.");

        if (req.DiasUteis is < 1 or > 180)
            return Problem(statusCode: StatusCodes.Status400BadRequest, title: "Prazo inválido", detail: "O prazo em dias úteis deve estar entre 1 e 180.");

        string tenant;
        try
        {
            tenant = _tenantContext.ResolverTenantIdOuPadrao();
        }
        catch (ArgumentException ex)
        {
            return Problem(statusCode: StatusCodes.Status400BadRequest, title: "TenantId inválido", detail: ex.Message);
        }

        // Quando autenticado via JWT, o autor vem SEMPRE do token assinado (não pode ser forjado)
        var autorAutenticado = User?.Identity?.IsAuthenticated == true
            ? (User.FindFirstValue(ClaimTypes.Email) ?? User.FindFirstValue(ClaimTypes.Name))
            : null;
        var conferidoPor = !string.IsNullOrWhiteSpace(autorAutenticado)
            ? autorAutenticado
            : string.IsNullOrWhiteSpace(req.ConferidoPor) ? "conferencia-nao-autenticada" : req.ConferidoPor.Trim();

        var suspensoes = await _workspaceRepository.ListarSuspensoesLocaisAsync(tenant, ct);
        var feriadosLocais = suspensoes.Select(s => new FeriadoOuSuspensao(s.Data, s.Descricao)).ToList();

        var calculo = CalculadoraPrazoForense.Calcular(
            dataMarco: dataMarco,
            diasPrazoBase: req.DiasUteis,
            ehDisponibilizacaoDjen: req.EhDisponibilizacaoDjen,
            prazoEmDobro: req.PrazoEmDobro,
            siglaTribunal: req.Tribunal,
            suspensoesLocais: feriadosLocais);

        var registro = new RegistroAuditoriaPrazo(
            Id: string.Empty,
            TenantId: tenant,
            NumeroProcesso: req.NumeroProcesso.Trim(),
            ConferidoPor: conferidoPor,
            TimestampUtc: DateTime.UtcNow,
            DataDisponibilizacao: calculo.DataDisponibilizacao,
            DataPublicacao: calculo.DataPublicacao,
            DataInicioPrazo: calculo.DataInicioPrazo,
            DataTermoFatal: calculo.DataTermoFatal,
            DiasPrazoBase: calculo.DiasPrazoBase,
            PrazoEmDobro: calculo.PrazoEmDobro,
            DiasUteisTotal: calculo.DiasUteisTotal,
            SiglaTribunal: calculo.SiglaTribunal,
            BaseLegal: calculo.BaseLegal,
            FeriadosAplicados: calculo.FeriadosConsiderados,
            HashSha256: string.Empty);

        var salvo = await _auditoriaRepository.RegistrarAsync(registro, ct);
        return Ok(salvo);
    }

    [HttpGet("{numeroProcesso}")]
    public async Task<IActionResult> ListarPorProcesso(string numeroProcesso, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(numeroProcesso))
            return Problem(statusCode: StatusCodes.Status400BadRequest, title: "Número do processo obrigatório");

        try
        {
            var tenant = _tenantContext.ResolverTenantIdOuPadrao();
            var registros = await _auditoriaRepository.ListarPorProcessoAsync(tenant, numeroProcesso, ct);
            return Ok(registros);
        }
        catch (ArgumentException ex)
        {
            return Problem(statusCode: StatusCodes.Status400BadRequest, title: "TenantId inválido", detail: ex.Message);
        }
    }
}
