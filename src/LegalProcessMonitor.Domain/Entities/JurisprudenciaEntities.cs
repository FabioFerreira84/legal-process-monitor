using System;
using System.Collections.Generic;

namespace LegalProcessMonitor.Domain.Entities;

public sealed record JulgadoOficial(
    string Id,
    string Tribunal,
    string NumeroProcesso,
    string OrgaoJulgador,
    string Classe,
    DateOnly? DataPublicacao,
    string EmentaResumo,
    string FonteOficial,
    string? UrlOficial);

public sealed record ResultadoBuscaJurisprudencia(
    string Termo,
    string? Tribunal,
    int TotalEncontrado,
    IReadOnlyList<JulgadoOficial> Itens,
    string FonteConsultada,
    string? Aviso = null);
