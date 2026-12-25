using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using LegalProcessMonitor.Domain.Entities;

namespace LegalProcessMonitor.Domain.Interfaces;

public interface IRegraAlertaDjenRepository
{
    Task<IReadOnlyList<RegraAlertaDjen>> ListarAsync(string tenantId, CancellationToken ct = default);
    Task<RegraAlertaDjen> AdicionarAsync(RegraAlertaDjen regra, CancellationToken ct = default);
    Task<bool> RemoverAsync(string tenantId, string regraId, CancellationToken ct = default);
}

public interface IRefreshTokenRepository
{
    Task<RefreshTokenRegistro> CriarAsync(string usuarioId, string tenantId, string tokenHashSha256, System.DateTime expiraEmUtc, CancellationToken ct = default);
    Task<RefreshTokenRegistro?> ObterAtivoPorHashAsync(string tokenHashSha256, CancellationToken ct = default);
    Task<bool> RevogarPorHashAsync(string tokenHashSha256, CancellationToken ct = default);
    Task RevogarTodosDoUsuarioAsync(string usuarioId, CancellationToken ct = default);
}
