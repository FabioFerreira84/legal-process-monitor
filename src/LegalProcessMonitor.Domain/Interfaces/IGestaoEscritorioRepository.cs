using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using LegalProcessMonitor.Domain.Entities;

namespace LegalProcessMonitor.Domain.Interfaces;

public interface IGestaoEscritorioRepository
{
    Task<IReadOnlyList<ContatoComercial>> ListarContatosAsync(string tenantId, TipoContatoComercial? tipo = null, CancellationToken ct = default);
    Task<ContatoComercial?> ObterContatoAsync(string tenantId, string id, CancellationToken ct = default);
    Task<ContatoComercial> SalvarContatoAsync(ContatoComercial contato, CancellationToken ct = default);
    Task<bool> RemoverContatoAsync(string tenantId, string id, CancellationToken ct = default);

    Task<IReadOnlyList<LancamentoFinanceiro>> ListarLancamentosAsync(string tenantId, TipoLancamentoFinanceiro? tipo = null, CancellationToken ct = default);
    Task<LancamentoFinanceiro> SalvarLancamentoAsync(LancamentoFinanceiro lancamento, CancellationToken ct = default);
    Task<bool> RemoverLancamentoAsync(string tenantId, string id, CancellationToken ct = default);

    Task<ResumoFinanceiroEscritorio> ObterResumoFinanceiroAsync(string tenantId, CancellationToken ct = default);
    Task<IReadOnlyList<RentabilidadeProcesso>> ObterRentabilidadePorProcessoAsync(string tenantId, CancellationToken ct = default);
}
