using System.Threading;
using System.Threading.Tasks;
using LegalProcessMonitor.Domain.Entities;
using LegalProcessMonitor.Domain.Interfaces;
using Microsoft.AspNetCore.SignalR;

namespace LegalProcessMonitor.Api.Hubs;

public sealed class SignalRLegalOpsNotifier : ILegalOpsNotifier
{
    private readonly IHubContext<LegalOpsHub> _hubContext;

    public SignalRLegalOpsNotifier(IHubContext<LegalOpsHub> hubContext)
    {
        _hubContext = hubContext;
    }

    public Task NotificarTenantAsync(string tenantId, LegalOpsEvento evento, CancellationToken ct = default)
    {
        var normalizado = TenantValidador.NormalizarEValidar(tenantId);
        return _hubContext.Clients
            .Group(LegalOpsHub.NomeGrupoTenant(normalizado))
            .SendAsync("legalopsEvento", evento, ct);
    }
}
