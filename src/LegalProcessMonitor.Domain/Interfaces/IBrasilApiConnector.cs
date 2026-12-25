using System.Threading;
using System.Threading.Tasks;
using LegalProcessMonitor.Domain.Entities;

namespace LegalProcessMonitor.Domain.Interfaces;

public interface IBrasilApiConnector
{
    Task<DadosCnpjOficial?> ConsultarCnpjAsync(string cnpj, CancellationToken ct = default);
    Task<DadosCepOficial?> ConsultarCepAsync(string cep, CancellationToken ct = default);
}
