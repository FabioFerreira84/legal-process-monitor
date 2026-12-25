using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using LegalProcessMonitor.Domain.Entities;

namespace LegalProcessMonitor.Domain.Interfaces;

public interface IApiKeyRepository
{
    Task<ApiKeyMetadata> CriarAsync(ApiKeyMetadata meta, string keyHashSha256, CancellationToken ct = default);
    Task<IReadOnlyList<ApiKeyMetadata>> ListarPorTenantAsync(string tenantId, CancellationToken ct = default);
    Task<ApiKeyMetadata?> ValidarERegistrarUsoAsync(string keyHashSha256, CancellationToken ct = default);
    Task<bool> RevogarAsync(string tenantId, string id, CancellationToken ct = default);
}
