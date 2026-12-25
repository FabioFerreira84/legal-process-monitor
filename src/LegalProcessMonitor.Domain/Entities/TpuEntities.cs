using System.Collections.Generic;

namespace LegalProcessMonitor.Domain.Entities;

public enum TipoTabelaTpu
{
    Classe = 1,
    Assunto = 2,
    Movimento = 3
}

public sealed record ItemTabelaTpu(
    int Codigo,
    TipoTabelaTpu Tipo,
    string Nome,
    int? CodigoPai,
    string? DescricaoTipo = null)
{
    public string TipoNome => DescricaoTipo ?? Tipo.ToString();
}

public sealed record ResultadoBuscaTpu(
    string? Termo,
    TipoTabelaTpu? Tipo,
    int TotalEncontrado,
    IReadOnlyList<ItemTabelaTpu> Itens,
    string FonteOficial = "CNJ — Tabelas Processuais Unificadas (TPU)");
