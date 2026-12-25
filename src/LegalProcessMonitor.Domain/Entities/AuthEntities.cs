using System;

namespace LegalProcessMonitor.Domain.Entities;

public static class PerfisUsuario
{
    public const string Admin = "Admin";
    public const string Advogado = "Advogado";
    public const string Estagiario = "Estagiario";

    public static bool EhValido(string? role) =>
        role is Admin or Advogado or Estagiario;
}

public sealed record UsuarioSistema(
    string Id,
    string TenantId,
    string Email,
    string Nome,
    string Role,
    string PasswordHash,
    DateTime CriadoEmUtc);

public sealed record UsuarioPublico(
    string Id,
    string TenantId,
    string Email,
    string Nome,
    string Role,
    DateTime CriadoEmUtc)
{
    public static UsuarioPublico DeUsuario(UsuarioSistema u) =>
        new(u.Id, u.TenantId, u.Email, u.Nome, u.Role, u.CriadoEmUtc);
}
