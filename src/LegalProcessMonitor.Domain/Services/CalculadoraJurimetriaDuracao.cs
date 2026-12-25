using System;
using System.Collections.Generic;
using System.Linq;
using LegalProcessMonitor.Domain.Entities;

namespace LegalProcessMonitor.Domain.Services;

/// <summary>
/// Calcula métricas descritivas reais de duração processual (em dias corridos) a partir dos autos salvos no repositório.
/// Inspirado na abordagem de análise de sobrevivência/duração de jjesusfilho/datajud, sem fabricar "chance de ganhar".
/// </summary>
public static class CalculadoraJurimetriaDuracao
{
    private static readonly HashSet<int> CodigosTpuMarcoFinal =
    [
        193, // Julgamento
        219, // Procedência
        220, // Improcedência
        221, // Procedência em Parte
        237, // Provimento
        238, // Provimento em Parte
        239, // Não-Provimento
        246, // Arquivamento Definitivo
        466, // Homologação de Acordo
        848  // Trânsito em julgado
    ];

    private static readonly string[] TermosMarcoFinal =
    [
        "trânsito em julgado",
        "transito em julgado",
        "julgamento",
        "acórdão",
        "acordao",
        "sentença",
        "sentenca",
        "arquivamento definitivo",
        "homologação de acordo",
        "homologacao de acordo"
    ];

    public static RelatorioJurimetriaDuracao Calcular(
        IReadOnlyCollection<Processo> processos,
        string? filtroTribunal = null,
        int diasLimiteParado = 90,
        DateTime? referenciaUtc = null)
    {
        var agora = referenciaUtc ?? DateTime.UtcNow;
        var filtrados = string.IsNullOrWhiteSpace(filtroTribunal)
            ? processos.ToList()
            : processos
                .Where(p => string.Equals(p.Tribunal, filtroTribunal.Trim(), StringComparison.OrdinalIgnoreCase))
                .ToList();

        var medicoes = new List<(string Tribunal, string Classe, string Orgao, int Dias)>();
        var parados = new List<AlertaProcessoParado>();

        foreach (var p in filtrados)
        {
            var inicio = p.DataDistribuicao
                ?? (p.Movimentacoes.Count > 0 ? p.Movimentacoes.Min(m => m.DataHora) : (DateTime?)null);

            if (!inicio.HasValue) continue;

            var fim = ObterDataFim(p);
            if (!fim.HasValue || fim.Value < inicio.Value) continue;

            var dias = (int)Math.Floor((fim.Value - inicio.Value).TotalDays);
            if (dias < 0) continue;

            var trib = string.IsNullOrWhiteSpace(p.Tribunal) ? "NÃO INFORMADO" : p.Tribunal.Trim().ToUpperInvariant();
            var classe = string.IsNullOrWhiteSpace(p.Classe) ? "Não informada" : p.Classe.Trim();
            var orgao = string.IsNullOrWhiteSpace(p.OrgaoJulgador) ? "Não informado" : p.OrgaoJulgador.Trim();

            medicoes.Add((trib, classe, orgao, dias));

            if (p.Movimentacoes.Count > 0)
            {
                var ultimaMov = p.Movimentacoes.Max(m => m.DataHora);
                var diasParado = (int)Math.Floor((agora - ultimaMov).TotalDays);
                if (diasParado >= Math.Max(1, diasLimiteParado))
                {
                    parados.Add(new AlertaProcessoParado(
                        p.NumeroCnjFormatado, trib, p.OrgaoJulgador, p.Classe, diasParado));
                }
            }
        }

        double? mediaGeral = medicoes.Count > 0 ? Math.Round(medicoes.Average(m => m.Dias), 1) : null;
        double? medianaGeral = medicoes.Count > 0 ? CalcularMediana(medicoes.Select(m => m.Dias)) : null;

        var porTribunal = medicoes
            .GroupBy(m => m.Tribunal, StringComparer.OrdinalIgnoreCase)
            .Select(g => CriarGrupo(g.Key, g.Select(x => x.Dias).ToList()))
            .OrderByDescending(g => g.TotalProcessosAmostra)
            .ThenBy(g => g.Grupo, StringComparer.OrdinalIgnoreCase)
            .ToList();

        var porClasse = medicoes
            .GroupBy(m => m.Classe, StringComparer.OrdinalIgnoreCase)
            .Select(g => CriarGrupo(g.Key, g.Select(x => x.Dias).ToList()))
            .OrderByDescending(g => g.TotalProcessosAmostra)
            .ThenBy(g => g.Grupo, StringComparer.OrdinalIgnoreCase)
            .ToList();

        string? aviso = medicoes.Count switch
        {
            0 => "Nenhum processo salvo possui datas suficientes para cálculo de duração. Consulte autos no Dossiê para formar a amostra.",
            < 5 => $"Amostra pequena (N = {medicoes.Count}). Use estes valores apenas como referência descritiva do seu acervo, não como projeção estatística.",
            _ => null
        };

        var porOrgao = medicoes
            .GroupBy(m => m.Orgao, StringComparer.OrdinalIgnoreCase)
            .Select(g => CriarGrupo(g.Key, g.Select(x => x.Dias).ToList()))
            .OrderByDescending(g => g.MediaDias)
            .ThenByDescending(g => g.TotalProcessosAmostra)
            .ToList();

        var paradosOrdenados = parados
            .OrderByDescending(x => x.DiasSemMovimentacao)
            .ToList();

        return new RelatorioJurimetriaDuracao(
            TotalProcessosAnalisados: filtrados.Count,
            TotalComDuracaoMensuravel: medicoes.Count,
            MediaGeralDias: mediaGeral,
            MedianaGeralDias: medianaGeral,
            PorTribunal: porTribunal,
            PorClasse: porClasse,
            Metodologia: "Dias corridos entre distribuição (ou 1ª movimentação) e marco final TPU/CNJ (julgamento, acórdão, trânsito em julgado, acordo ou arquivamento) ou última movimentação registrada.",
            AvisoAmostra: aviso,
            PorOrgaoJulgador: porOrgao,
            ProcessosParados: paradosOrdenados);
    }

    private static DateTime? ObterDataFim(Processo p)
    {
        if (p.Movimentacoes.Count == 0) return null;

        var marcosFinais = p.Movimentacoes
            .Where(m =>
                (m.CodigoNacional.HasValue && CodigosTpuMarcoFinal.Contains(m.CodigoNacional.Value)) ||
                TermosMarcoFinal.Any(t =>
                    (!string.IsNullOrWhiteSpace(m.Titulo) && m.Titulo.Contains(t, StringComparison.OrdinalIgnoreCase)) ||
                    (!string.IsNullOrWhiteSpace(m.Descricao) && m.Descricao.Contains(t, StringComparison.OrdinalIgnoreCase))))
            .ToList();

        if (marcosFinais.Count > 0)
        {
            return marcosFinais.Max(m => m.DataHora);
        }

        return p.Movimentacoes.Max(m => m.DataHora);
    }

    private static MetricaDuracaoGrupo CriarGrupo(string grupo, List<int> dias)
    {
        dias.Sort();
        return new MetricaDuracaoGrupo(
            Grupo: grupo,
            TotalProcessosAmostra: dias.Count,
            MediaDias: Math.Round(dias.Average(), 1),
            MedianaDias: CalcularMediana(dias),
            MinDias: dias[0],
            MaxDias: dias[^1]);
    }

    private static double CalcularMediana(IEnumerable<int> valores)
    {
        var sorted = valores.OrderBy(v => v).ToList();
        var n = sorted.Count;
        if (n == 0) return 0;
        if (n % 2 == 1) return sorted[n / 2];
        return Math.Round((sorted[(n / 2) - 1] + sorted[n / 2]) / 2.0, 1);
    }
}
