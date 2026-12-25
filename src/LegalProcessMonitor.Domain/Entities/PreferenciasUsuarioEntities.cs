using System;
using System.Collections.Generic;

namespace LegalProcessMonitor.Domain.Entities;

public sealed record PreferenciasUsuario(
    string TenantId,
    string UsuarioChave,
    string TelaInicial,
    IReadOnlyList<string> OrdemMenuSidebar,
    IReadOnlyList<string> ItensMenuOcultos,
    DateTime AtualizadoEmUtc);

public sealed record AtualizarPreferenciasRequest(
    string? TelaInicial,
    IReadOnlyList<string>? OrdemMenuSidebar,
    IReadOnlyList<string>? ItensMenuOcultos);
