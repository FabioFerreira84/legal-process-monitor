using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using LegalProcessMonitor.Domain.Entities;

namespace LegalProcessMonitor.Domain.Interfaces;

public interface ITpuCatalogRepository
{
    Task<IReadOnlyList<ItemTabelaTpu>> BuscarAsync(
        string? termo,
        TipoTabelaTpu? tipo = null,
        int limite = 20,
        CancellationToken ct = default);

    Task<ItemTabelaTpu?> ObterPorCodigoAsync(
        int codigo,
        TipoTabelaTpu? tipo = null,
        CancellationToken ct = default);

    Task<int> ContarAsync(TipoTabelaTpu? tipo = null, CancellationToken ct = default);

    Task<int> ImportarLoteAsync(IReadOnlyList<ItemTabelaTpu> itens, CancellationToken ct = default);
}
