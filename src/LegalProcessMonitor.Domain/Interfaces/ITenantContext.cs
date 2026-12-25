namespace LegalProcessMonitor.Domain.Interfaces;

/// <summary>
/// Resolve o identificador do escritório (TenantId) da requisição atual.
/// Quando o usuário está autenticado via JWT, o claim tenant_id é sempre autoritativo
/// e impede spoofing via header X-Tenant-Id (prevenção de IDOR).
/// </summary>
public interface ITenantContext
{
    string? TenantIdAutenticado { get; }
    string ResolverTenantIdOuPadrao(string padrao = "escritorio-ferreira");
}
