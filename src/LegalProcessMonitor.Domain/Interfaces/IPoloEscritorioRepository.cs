using System.Threading;
using System.Threading.Tasks;
using LegalProcessMonitor.Domain.Entities;

namespace LegalProcessMonitor.Domain.Interfaces;

public interface IPoloEscritorioRepository
{
    Task<PoloEscritorio> ObterAsync(string tenantId, string numeroCnjLimpo, CancellationToken ct = default);
    Task SalvarAsync(string tenantId, string numeroCnjLimpo, PoloEscritorio polo, CancellationToken ct = default);
}
