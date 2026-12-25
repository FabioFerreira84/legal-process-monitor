using System;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using LegalProcessMonitor.Domain.Entities;
using LegalProcessMonitor.Domain.Interfaces;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace LegalProcessMonitor.Api.Controllers;

[ApiController]
[Route("api/api-keys")]
public sealed class ApiKeysController : ControllerBase
{
    private readonly IApiKeyRepository _repository;
    private readonly ITenantContext _tenantContext;

    public ApiKeysController(IApiKeyRepository repository, ITenantContext tenantContext)
    {
        _repository = repository;
        _tenantContext = tenantContext;
    }

    public sealed record CriarApiKeyRequest(string Nome, string Escopo = "read:all");

    public sealed record CriarApiKeyResponse(
        string Id,
        string Nome,
        string Prefixo,
        string Escopo,
        string ChaveUnica,
        DateTime CriadoEmUtc);

    [HttpPost]
    public async Task<IActionResult> Criar([FromBody] CriarApiKeyRequest req, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(req.Nome))
            return Problem(statusCode: StatusCodes.Status400BadRequest, title: "Nome obrigatório");

        string tenant;
        try
        {
            tenant = _tenantContext.ResolverTenantIdOuPadrao();
        }
        catch (ArgumentException ex)
        {
            return Problem(statusCode: StatusCodes.Status400BadRequest, title: "TenantId inválido", detail: ex.Message);
        }

        var rawSecret = Convert.ToBase64String(RandomNumberGenerator.GetBytes(24))
            .TrimEnd('=').Replace('+', '-').Replace('/', '_');
        var fullKey = $"lf_live_{rawSecret}";
        var prefix = fullKey[..16];
        var hash = HashKey(fullKey);

        var meta = new ApiKeyMetadata(
            Id: string.Empty,
            TenantId: tenant,
            Nome: req.Nome.Trim(),
            Prefixo: prefix,
            Escopo: string.IsNullOrWhiteSpace(req.Escopo) ? "read:all" : req.Escopo.Trim(),
            CriadoEmUtc: DateTime.UtcNow,
            RevogadoEmUtc: null,
            UltimoUsoEmUtc: null);

        var salvo = await _repository.CriarAsync(meta, hash, ct);
        return Ok(new CriarApiKeyResponse(salvo.Id, salvo.Nome, salvo.Prefixo, salvo.Escopo, fullKey, salvo.CriadoEmUtc));
    }

    [HttpGet]
    public async Task<IActionResult> Listar(CancellationToken ct = default)
    {
        try
        {
            var tenant = _tenantContext.ResolverTenantIdOuPadrao();
            return Ok(await _repository.ListarPorTenantAsync(tenant, ct));
        }
        catch (ArgumentException ex)
        {
            return Problem(statusCode: StatusCodes.Status400BadRequest, title: "TenantId inválido", detail: ex.Message);
        }
    }

    [HttpDelete("{id}")]
    public async Task<IActionResult> Revogar(string id, CancellationToken ct = default)
    {
        try
        {
            var tenant = _tenantContext.ResolverTenantIdOuPadrao();
            var ok = await _repository.RevogarAsync(tenant, id, ct);
            if (!ok)
                return Problem(statusCode: StatusCodes.Status404NotFound, title: "API Key não encontrada ou já revogada");

            return Ok(new { revogado = true });
        }
        catch (ArgumentException ex)
        {
            return Problem(statusCode: StatusCodes.Status400BadRequest, title: "TenantId inválido", detail: ex.Message);
        }
    }

    public static string HashKey(string rawKey)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(rawKey));
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }
}
