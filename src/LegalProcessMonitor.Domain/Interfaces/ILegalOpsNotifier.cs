using System;
using System.Threading;
using System.Threading.Tasks;

namespace LegalProcessMonitor.Domain.Interfaces;

public sealed record LegalOpsEvento(
    string Tipo,
    string TenantId,
    string Titulo,
    string Mensagem,
    DateTime TimestampUtc,
    object? Dados = null);

public interface ILegalOpsNotifier
{
    Task NotificarTenantAsync(string tenantId, LegalOpsEvento evento, CancellationToken ct = default);
}
