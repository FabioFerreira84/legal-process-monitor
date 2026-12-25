using System.Collections.Generic;

namespace LegalProcessMonitor.Domain.Entities;

public enum PoloEscritorio
{
    Indefinido = 0,
    Autor = 1,
    Reu = 2
}

public sealed record ModeloPecaJuridica(
    string Id,
    string Titulo,
    string BaseLegal,
    string Resumo,
    PoloEscritorio? PoloRestrito, // null = comum a ambos os polos
    string ConteudoTemplate);

public sealed record DiagnosticoPoloProcesso(
    PoloEscritorio Polo,
    string Titulo,
    string FocoPrincipal,
    IReadOnlyList<string> PontosDeAtencao,
    IReadOnlyList<string> PecasRecomendadasIds);

public sealed record SalvarPoloRequest(PoloEscritorio Polo);

public sealed record GerarPecaRequest(
    string ModeloId,
    PoloEscritorio Polo,
    string? ContatoId = null,
    string? NumeroProcesso = null,
    string? Tribunal = null,
    string? Classe = null,
    string? OrgaoJulgador = null,
    string? FatosOuComplemento = null);

public sealed record PecaGeradaResult(
    string ModeloId,
    string Titulo,
    string BaseLegal,
    PoloEscritorio Polo,
    string TextoFinal,
    IReadOnlyList<string> CamposPreenchidos,
    IReadOnlyList<string> CamposPendentes,
    DiagnosticoPoloProcesso Diagnostico);
