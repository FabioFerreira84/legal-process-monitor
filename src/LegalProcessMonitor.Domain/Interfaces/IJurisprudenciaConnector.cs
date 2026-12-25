using System.Threading;
using System.Threading.Tasks;
using LegalProcessMonitor.Domain.Entities;

namespace LegalProcessMonitor.Domain.Interfaces;

public interface IJurisprudenciaConnector
{
    string CodigoFonte => "DJEN";

    Task<ResultadoBuscaJurisprudencia> BuscarAsync(
        string termo,
        string? siglaTribunal = null,
        int limite = 10,
        CancellationToken ct = default);
}
