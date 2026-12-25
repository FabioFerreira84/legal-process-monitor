using System;
using System.Collections.Generic;

namespace LegalProcessMonitor.Domain.Entities;

public sealed record VisaoSalvaUsuario(
    string Id,
    string TenantId,
    string UsuarioId,
    string Modulo,
    string Nome,
    string FiltrosJson,
    DateTime CriadoEmUtc);

public sealed record CriarVisaoSalvaRequest(
    string Modulo,
    string Nome,
    string FiltrosJson);

public sealed record NotaInternaProcesso(
    string Id,
    string TenantId,
    string NumeroCnjLimpo,
    string Autor,
    string Conteudo,
    int Versao,
    DateTime CriadoEmUtc,
    DateTime AtualizadoEmUtc);

public sealed record VersaoNotaHistorico(
    string Id,
    string NotaId,
    int Versao,
    string Autor,
    string Conteudo,
    DateTime RegistradoEmUtc);

public sealed record SalvarNotaProcessoRequest(string Conteudo);

public sealed record ItemChecklistTpu(
    string Codigo,
    string Titulo,
    string BaseLegal,
    bool Obrigatorio);

public sealed record ChecklistClasseTpu(
    int CodigoClasseTpu,
    string NomeClasse,
    IReadOnlyList<ItemChecklistTpu> Itens);
