using System;
using System.Threading;
using System.Threading.Tasks;

namespace LegalProcessMonitor.Domain.Interfaces;

public interface IConectorCacheRepository
{
    Task<string?> ObterAsync(string chave, CancellationToken ct = default);
    Task SalvarAsync(string chave, string payloadJson, TimeSpan ttl, CancellationToken ct = default);
}
