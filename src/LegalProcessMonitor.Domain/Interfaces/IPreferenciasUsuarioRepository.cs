using System.Threading;
using System.Threading.Tasks;
using LegalProcessMonitor.Domain.Entities;

namespace LegalProcessMonitor.Domain.Interfaces;

public interface IPreferenciasUsuarioRepository
{
    Task<PreferenciasUsuario?> ObterAsync(string tenantId, string usuarioChave, CancellationToken ct = default);
    Task SalvarAsync(PreferenciasUsuario preferencias, CancellationToken ct = default);
}
