using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using LegalProcessMonitor.Domain.Entities;

namespace LegalProcessMonitor.Domain.Interfaces;

public interface IAtividadeWorkspaceRepository
{
    Task<EventoAtividadeWorkspace> RegistrarAsync(EventoAtividadeWorkspace evento, CancellationToken ct = default);
    Task<IReadOnlyList<EventoAtividadeWorkspace>> ListarRecentesAsync(string tenantId, int limite = 50, CancellationToken ct = default);
}
