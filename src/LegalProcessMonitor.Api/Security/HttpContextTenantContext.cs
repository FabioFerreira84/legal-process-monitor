using System.Linq;
using LegalProcessMonitor.Domain.Entities;
using LegalProcessMonitor.Domain.Interfaces;
using Microsoft.AspNetCore.Http;

namespace LegalProcessMonitor.Api.Security;

public sealed class HttpContextTenantContext : ITenantContext
{
    private readonly IHttpContextAccessor _httpContextAccessor;

    public HttpContextTenantContext(IHttpContextAccessor httpContextAccessor)
    {
        _httpContextAccessor = httpContextAccessor;
    }

    public string? TenantIdAutenticado
    {
        get
        {
            var user = _httpContextAccessor.HttpContext?.User;
            if (user?.Identity?.IsAuthenticated != true)
                return null;

            return user.FindFirst("tenant_id")?.Value;
        }
    }

    public string ResolverTenantIdOuPadrao(string padrao = "escritorio-ferreira")
    {
        // Se autenticado, o claim tenant_id do JWT assinado prevalece SEMPRE sobre X-Tenant-Id (anti-IDOR)
        var autenticado = TenantIdAutenticado;
        if (!string.IsNullOrWhiteSpace(autenticado))
            return TenantValidador.NormalizarEValidar(autenticado);

        var header = _httpContextAccessor.HttpContext?.Request.Headers["X-Tenant-Id"].FirstOrDefault();
        var candidato = string.IsNullOrWhiteSpace(header) ? padrao : header;
        return TenantValidador.NormalizarEValidar(candidato);
    }
}
