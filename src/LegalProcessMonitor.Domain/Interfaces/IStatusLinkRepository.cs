using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using LegalProcessMonitor.Domain.Entities;

namespace LegalProcessMonitor.Domain.Interfaces;

public interface IStatusLinkRepository
{
    Task<StatusLinkProcesso> CriarAsync(StatusLinkProcesso link, string tokenHashSha256, CancellationToken ct = default);
    Task<IReadOnlyList<StatusLinkProcesso>> ListarPorTenantAsync(string tenantId, string? numeroProcesso = null, CancellationToken ct = default);
    Task<StatusLinkProcesso?> ObterAtivoPorTokenHashAsync(string tokenHashSha256, CancellationToken ct = default);
    Task<bool> RevogarAsync(string tenantId, string id, CancellationToken ct = default);
}
