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

    public async Task EntrarNoWorkspace(string tenantId)
    {
        var normalizado = TenantValidador.NormalizarEValidar(tenantId);
        await Groups.AddToGroupAsync(Context.ConnectionId, NomeGrupoTenant(normalizado));
    }

    public async Task SairDoWorkspace(string tenantId)
    {
        var normalizado = TenantValidador.NormalizarEValidar(tenantId);
        await Groups.RemoveFromGroupAsync(Context.ConnectionId, NomeGrupoTenant(normalizado));
    }
}
