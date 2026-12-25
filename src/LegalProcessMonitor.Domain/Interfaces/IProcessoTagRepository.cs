using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using LegalProcessMonitor.Domain.Entities;

namespace LegalProcessMonitor.Domain.Interfaces;

public interface IProcessoTagRepository
{
    Task<IReadOnlyList<ProcessoTag>> ListarAsync(string tenantId, string numeroCnjLimpo, CancellationToken ct = default);
    Task<ProcessoTag> AdicionarAsync(string tenantId, string numeroCnjLimpo, string nome, string corHex, CancellationToken ct = default);
    Task<bool> RemoverAsync(string tenantId, string numeroCnjLimpo, string tagId, CancellationToken ct = default);
}
