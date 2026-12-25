using System;

namespace LegalProcessMonitor.Domain.Entities;

public sealed record StatusLinkProcesso(
    string Id,
    string TenantId,
    string NumeroProcesso,
    string Tribunal,
    string Classe,
    string StatusAtual,
    string ResumoSimples,
    DateTime CriadoEmUtc,
    DateTime ExpiraEmUtc,
    DateTime? RevogadoEmUtc);

/// <summary>
/// DTO estritamente público e somente leitura retornado pelo Status Link sem senha.
/// Nunca expõe tenantId, dados financeiros, notas internas ou hashes.
/// </summary>
public sealed record StatusPublicoProcessoDto(
    string NumeroProcesso,
    string Tribunal,
    string Classe,
    string StatusAtual,
    string ResumoSimples,
    DateTime AtualizadoEmUtc,
    DateTime ExpiraEmUtc,
    string MensagemWhatsApp);
