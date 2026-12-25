using System;
using System.Collections.Generic;
using LegalProcessMonitor.Domain.Services;

namespace LegalProcessMonitor.Domain.Entities;

/// <summary>
/// Registro imutável (append-only) de conferência de prazo processual.
/// Permite comprovar posteriormente quais parâmetros, feriados e regra legal
/// geraram um termo fatal específico.
/// </summary>
public sealed record RegistroAuditoriaPrazo(
    string Id,
    string TenantId,
    string NumeroProcesso,
    string ConferidoPor,
    DateTime TimestampUtc,
    DateOnly DataDisponibilizacao,
    DateOnly DataPublicacao,
    DateOnly DataInicioPrazo,
    DateOnly DataTermoFatal,
    int DiasPrazoBase,
    bool PrazoEmDobro,
    int DiasUteisTotal,
    string SiglaTribunal,
    string BaseLegal,
    IReadOnlyList<FeriadoOuSuspensao> FeriadosAplicados,
    string HashSha256);
