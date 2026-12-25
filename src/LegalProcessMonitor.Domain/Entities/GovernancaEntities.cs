using System;

namespace LegalProcessMonitor.Domain.Entities;

public sealed record EventoAtividadeWorkspace(
    string Id,
    string TenantId,
    string Ator,
    string Acao,
    string EntidadeTipo,
    string? EntidadeId,
    string? Detalhes,
    DateTime CriadoEmUtc);

public sealed record RegistrarAtividadeRequest(
    string Acao,
    string EntidadeTipo,
    string? EntidadeId = null,
    string? Detalhes = null);

public sealed record ResultadoBackupSqlite(
    string ArquivoBackup,
    long TamanhoBytes,
    string Sha256,
    DateTime CriadoEmUtc);
