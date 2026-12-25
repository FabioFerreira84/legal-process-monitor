using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using LegalProcessMonitor.Domain.Entities;

namespace LegalProcessMonitor.Domain.Interfaces;

/// <summary>
/// Contrato estritamente append-only: registros de auditoria não podem ser alterados nem excluídos.
/// </summary>
public interface IAuditoriaPrazoRepository
{
    Task<RegistroAuditoriaPrazo> RegistrarAsync(RegistroAuditoriaPrazo registro, CancellationToken ct = default);
    Task<IReadOnlyList<RegistroAuditoriaPrazo>> ListarPorProcessoAsync(string tenantId, string numeroProcesso, CancellationToken ct = default);
}
