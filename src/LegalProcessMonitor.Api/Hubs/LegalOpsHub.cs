using System.Threading.Tasks;
using LegalProcessMonitor.Domain.Entities;
using Microsoft.AspNetCore.SignalR;

namespace LegalProcessMonitor.Api.Hubs;

/// <summary>
/// Hub SignalR multi-tenant para notificações em tempo real (alertas DJEN, Kanban, PDFs e Financeiro).
/// Em produção multi-instância, acoplar backplane Redis (AddStackExchangeRedis).
/// </summary>
public sealed class LegalOpsHub : Hub
{
    public const string HubPath = "/hubs/legalops";

    public static string NomeGrupoTenant(string tenantId) => $"tenant:{tenantId}";

    private string ResolverTenantSeguro(string tenantIdSolicitado)
    {
        // Anti-IDOR: se autenticado via JWT, o claim tenant_id assinado prevalece SEMPRE sobre o argumento do cliente
        if (Context.User?.Identity?.IsAuthenticated == true)
        {
            var claimTenant = Context.User.FindFirst("tenant_id")?.Value;
            if (!string.IsNullOrWhiteSpace(claimTenant))
                return TenantValidador.NormalizarEValidar(claimTenant);
        }

        return TenantValidador.NormalizarEValidar(tenantIdSolicitado);
    }

    public async Task EntrarNoWorkspace(string tenantId)
    {
        var normalizado = ResolverTenantSeguro(tenantId);
        await Groups.AddToGroupAsync(Context.ConnectionId, NomeGrupoTenant(normalizado));
    }

    public async Task SairDoWorkspace(string tenantId)
    {
        var normalizado = ResolverTenantSeguro(tenantId);
        await Groups.RemoveFromGroupAsync(Context.ConnectionId, NomeGrupoTenant(normalizado));
    }
}
