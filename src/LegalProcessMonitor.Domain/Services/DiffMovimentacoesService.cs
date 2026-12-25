using System;
using System.Collections.Generic;
using System.Linq;
using LegalProcessMonitor.Domain.Entities;

namespace LegalProcessMonitor.Domain.Services;

/// <summary>
/// Calcula de forma determinística apenas as movimentações novas entre dois snapshots processuais.
/// </summary>
public static class DiffMovimentacoesService
{
    public static ResultadoDiffMovimentacoes Calcular(
        IReadOnlyList<Movimentacao>? anteriores,
        IReadOnlyList<Movimentacao>? atuais)
    {
        var prev = anteriores ?? Array.Empty<Movimentacao>();
        var curr = atuais ?? Array.Empty<Movimentacao>();

        var assinaturas = new HashSet<string>(
            prev.Select(Assinatura),
            StringComparer.OrdinalIgnoreCase);

        var novas = curr
            .Where(m => !assinaturas.Contains(Assinatura(m)))
            .ToList();

        return new ResultadoDiffMovimentacoes(prev.Count, curr.Count, novas);
    }

    private static string Assinatura(Movimentacao m)
    {
        var data = m.DataHora.ToString("yyyy-MM-dd");
        var titulo = (m.Titulo ?? string.Empty).Trim();
        var desc = (m.Descricao ?? string.Empty).Trim();
        return $"{data}|{titulo}|{desc}";
    }
}
