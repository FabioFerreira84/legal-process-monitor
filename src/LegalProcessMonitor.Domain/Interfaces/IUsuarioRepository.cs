using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using LegalProcessMonitor.Domain.Entities;

namespace LegalProcessMonitor.Domain.Interfaces;

public interface IUsuarioRepository
{
    Task<UsuarioSistema?> ObterPorEmailAsync(string email, CancellationToken ct = default);
    Task<UsuarioSistema?> ObterPorIdAsync(string id, CancellationToken ct = default);
    Task<IReadOnlyList<UsuarioPublico>> ListarPorTenantAsync(string tenantId, CancellationToken ct = default);
    Task<UsuarioSistema> CriarAsync(UsuarioSistema usuario, CancellationToken ct = default);
    Task AtualizarSenhaAsync(string usuarioId, string novoPasswordHash, CancellationToken ct = default);
    Task MarcarEmailVerificadoAsync(string usuarioId, CancellationToken ct = default);
    Task CriarTokenAcaoAsync(string usuarioId, string tipo, string tokenHash, DateTime expiraEmUtc, CancellationToken ct = default);
    Task<string?> ConsumirTokenAcaoAsync(string tokenHash, string tipo, CancellationToken ct = default);
}
