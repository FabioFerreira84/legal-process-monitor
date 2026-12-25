using System.Collections.Generic;

namespace LegalProcessMonitor.Domain.Entities;

public sealed record MetricaDuracaoGrupo(
    string Grupo,
    int TotalProcessosAmostra,
    double MediaDias,
    double MedianaDias,
    int MinDias,
    int MaxDias);

public sealed record AlertaProcessoParado(
    string NumeroCnjFormatado,
    string Tribunal,
    string? OrgaoJulgador,
    string? Classe,
    int DiasSemMovimentacao);

public sealed record RelatorioJurimetriaDuracao(
    int TotalProcessosAnalisados,
    int TotalComDuracaoMensuravel,
    double? MediaGeralDias,
    double? MedianaGeralDias,
    IReadOnlyList<MetricaDuracaoGrupo> PorTribunal,
    IReadOnlyList<MetricaDuracaoGrupo> PorClasse,
    string Metodologia,
    string? AvisoAmostra = null,
    IReadOnlyList<MetricaDuracaoGrupo>? PorOrgaoJulgador = null,
    IReadOnlyList<AlertaProcessoParado>? ProcessosParados = null);
