using System;
using System.Collections.Generic;

namespace LegalProcessMonitor.Domain.Entities;

public sealed record ApiKeyMetadata(
    string Id,
    string TenantId,
    string Nome,
    string Prefixo,
    string Escopo,
    DateTime CriadoEmUtc,
    DateTime? RevogadoEmUtc,
    DateTime? UltimoUsoEmUtc);

public sealed record CitacaoFonte(
    string TipoFonte,
    string FonteId,
    string Titulo,
    string Trecho);

public sealed record RespostaAssistidaDto(
    string Pergunta,
    bool EncontrouFontes,
    string Resposta,
    IReadOnlyList<CitacaoFonte> Citacoes,
    string AvisoCompliance);
