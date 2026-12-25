using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using LegalProcessMonitor.Domain.Entities;

namespace LegalProcessMonitor.Domain.Interfaces;

public interface IProdutividadeRepository
{
    Task<IReadOnlyList<VisaoSalvaUsuario>> ListarVisoesAsync(
        string tenantId, string usuarioId, string? modulo = null, CancellationToken ct = default);

    Task<VisaoSalvaUsuario> SalvarVisaoAsync(
        VisaoSalvaUsuario visao, CancellationToken ct = default);

    Task<bool> RemoverVisaoAsync(
        string tenantId, string usuarioId, string visaoId, CancellationToken ct = default);

    Task<IReadOnlyList<NotaInternaProcesso>> ListarNotasProcessoAsync(
        string tenantId, string numeroCnjLimpo, CancellationToken ct = default);

    Task<NotaInternaProcesso> CriarNotaProcessoAsync(
        string tenantId, string numeroCnjLimpo, string autor, string conteudo, CancellationToken ct = default);

    Task<NotaInternaProcesso?> AtualizarNotaProcessoAsync(
        string tenantId, string notaId, string autor, string conteudo, CancellationToken ct = default);

    Task<IReadOnlyList<VersaoNotaHistorico>> ListarHistoricoNotaAsync(
        string tenantId, string notaId, CancellationToken ct = default);
}
