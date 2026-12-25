using System;
using System.Collections.Generic;

namespace LegalProcessMonitor.Domain.Entities;

public sealed record RegraAlertaDjen(
    string Id,
    string TenantId,
    string PalavraChave,
    string? TribunalFiltro,
    string Prioridade,
    bool Ativa,
    DateTime CriadoEmUtc);

public sealed record CriarRegraAlertaRequest(
    string PalavraChave,
    string? TribunalFiltro = null,
    string Prioridade = "Alta");

public sealed record TestarRegrasAlertaRequest(
    string TextoPublicacao,
    string? Tribunal = null);

public sealed record ResultadoDiffMovimentacoes(
    int TotalAnteriores,
    int TotalAtuais,
    IReadOnlyList<Movimentacao> NovasMovimentacoes);

public sealed record RefreshTokenRegistro(
    string Id,
    string UsuarioId,
    string TenantId,
    string TokenHashSha256,
    DateTime ExpiraEmUtc,
    DateTime CriadoEmUtc,
    DateTime? RevogadoEmUtc);
