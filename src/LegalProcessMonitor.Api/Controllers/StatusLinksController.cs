using System;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using LegalProcessMonitor.Domain.Entities;
using LegalProcessMonitor.Domain.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace LegalProcessMonitor.Api.Controllers;

[ApiController]
public sealed class StatusLinksController : ControllerBase
{
    private readonly IStatusLinkRepository _repository;
    private readonly ITenantContext _tenantContext;

    public StatusLinksController(IStatusLinkRepository repository, ITenantContext tenantContext)
    {
        _repository = repository;
        _tenantContext = tenantContext;
    }

    public sealed record CriarStatusLinkRequest(
        string NumeroProcesso,
        string Tribunal,
        string Classe,
        string StatusAtual,
        string ResumoSimples,
        int ValidadeDias = 30);

    public sealed record CriarStatusLinkResponse(
        string Id,
        string TokenUnico,
        string EndpointPublico,
        DateTime ExpiraEmUtc,
        string MensagemWhatsApp);

    [HttpPost("api/status-links")]
    public async Task<IActionResult> CriarLink([FromBody] CriarStatusLinkRequest req, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(req.NumeroProcesso) || string.IsNullOrWhiteSpace(req.ResumoSimples))
            return Problem(statusCode: StatusCodes.Status400BadRequest, title: "Campos obrigatórios", detail: "Informe numeroProcesso e resumoSimples.");

        if (req.ValidadeDias is < 1 or > 365)
            return Problem(statusCode: StatusCodes.Status400BadRequest, title: "Validade inválida", detail: "ValidadeDias deve estar entre 1 e 365.");

        string tenant;
        try
        {
            tenant = _tenantContext.ResolverTenantIdOuPadrao();
        }
        catch (ArgumentException ex)
        {
            return Problem(statusCode: StatusCodes.Status400BadRequest, title: "TenantId inválido", detail: ex.Message);
        }

        // Token CSPRNG URL-safe (256 bits) — apenas o hash SHA-256 é persistido no banco
        var rawToken = Base64UrlEncode(RandomNumberGenerator.GetBytes(32));
        var tokenHash = HashToken(rawToken);
        var expira = DateTime.UtcNow.AddDays(req.ValidadeDias);

        var link = new StatusLinkProcesso(
            Id: string.Empty,
            TenantId: tenant,
            NumeroProcesso: req.NumeroProcesso.Trim(),
            Tribunal: string.IsNullOrWhiteSpace(req.Tribunal) ? "CNJ" : req.Tribunal.Trim().ToUpperInvariant(),
            Classe: string.IsNullOrWhiteSpace(req.Classe) ? "Processo Judicial" : req.Classe.Trim(),
            StatusAtual: string.IsNullOrWhiteSpace(req.StatusAtual) ? "Em andamento" : req.StatusAtual.Trim(),
            ResumoSimples: req.ResumoSimples.Trim(),
            CriadoEmUtc: DateTime.UtcNow,
            ExpiraEmUtc: expira,
            RevogadoEmUtc: null);

        var salvo = await _repository.CriarAsync(link, tokenHash, ct);
        var endpointPublico = $"/api/publico/status/{rawToken}";
        var msg = MontarMensagemWhatsApp(salvo, rawToken);

        return Ok(new CriarStatusLinkResponse(salvo.Id, rawToken, endpointPublico, salvo.ExpiraEmUtc, msg));
    }

    [HttpGet("api/status-links")]
    public async Task<IActionResult> ListarLinks([FromQuery] string? numeroProcesso = null, CancellationToken ct = default)
    {
        try
        {
            var tenant = _tenantContext.ResolverTenantIdOuPadrao();
            var lista = await _repository.ListarPorTenantAsync(tenant, numeroProcesso, ct);
            return Ok(lista);
        }
        catch (ArgumentException ex)
        {
            return Problem(statusCode: StatusCodes.Status400BadRequest, title: "TenantId inválido", detail: ex.Message);
        }
    }

    [HttpDelete("api/status-links/{id}")]
    public async Task<IActionResult> RevogarLink(string id, CancellationToken ct = default)
    {
        try
        {
            var tenant = _tenantContext.ResolverTenantIdOuPadrao();
            var revogado = await _repository.RevogarAsync(tenant, id, ct);
            if (!revogado)
                return Problem(statusCode: StatusCodes.Status404NotFound, title: "Link não encontrado ou já revogado");

            return Ok(new { revogado = true });
        }
        catch (ArgumentException ex)
        {
            return Problem(statusCode: StatusCodes.Status400BadRequest, title: "TenantId inválido", detail: ex.Message);
        }
    }

    /// <summary>
    /// Rota pública somente leitura: nunca expõe tenantId, dados financeiros ou hashes.
    /// </summary>
    [HttpGet("api/publico/status/{token}")]
    [AllowAnonymous]
    public async Task<IActionResult> ConsultarStatusPublico(string token, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(token) || token.Length < 20)
            return Problem(statusCode: StatusCodes.Status404NotFound, title: "Status Link inválido ou expirado");

        var tokenHash = HashToken(token.Trim());
        var link = await _repository.ObterAtivoPorTokenHashAsync(tokenHash, ct);
        if (link is null)
            return Problem(statusCode: StatusCodes.Status404NotFound, title: "Status Link inválido, revogado ou expirado");

        var dto = new StatusPublicoProcessoDto(
            NumeroProcesso: link.NumeroProcesso,
            Tribunal: link.Tribunal,
            Classe: link.Classe,
            StatusAtual: link.StatusAtual,
            ResumoSimples: link.ResumoSimples,
            AtualizadoEmUtc: link.CriadoEmUtc,
            ExpiraEmUtc: link.ExpiraEmUtc,
            MensagemWhatsApp: MontarMensagemWhatsApp(link, null));

        return Ok(dto);
    }

    internal static string HashToken(string rawToken)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(rawToken));
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }

    private static string Base64UrlEncode(byte[] bytes) =>
        Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    private static string MontarMensagemWhatsApp(StatusLinkProcesso link, string? token)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"Atualização do seu processo ({link.NumeroProcesso} — {link.Tribunal})");
        sb.AppendLine($"Situação atual: {link.StatusAtual}");
        sb.AppendLine($"Resumo: {link.ResumoSimples}");
        if (!string.IsNullOrWhiteSpace(token))
        {
            sb.AppendLine($"Consulta segura (válida até {link.ExpiraEmUtc:dd/MM/yyyy}): /api/publico/status/{token}");
        }
        return sb.ToString().Trim();
    }
}
