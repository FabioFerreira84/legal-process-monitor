using System.Collections.Generic;

namespace LegalProcessMonitor.Domain.Entities;

public sealed record MetricaDuracaoGrupo(
    string Grupo,
    int TotalProcessosAmostra,
    double MediaDias,
    double MedianaDias,
    int MinDias,
    int MaxDias);

public sealed record RelatorioJurimetriaDuracao(
    int TotalProcessosAnalisados,
    int TotalComDuracaoMensuravel,
    double? MediaGeralDias,
    double? MedianaGeralDias,
    IReadOnlyList<MetricaDuracaoGrupo> PorTribunal,
    IReadOnlyList<MetricaDuracaoGrupo> PorClasse,
    string Metodologia,
    string? AvisoAmostra = null);
