using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using LegalProcessMonitor.Domain.Entities;
using LegalProcessMonitor.Domain.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Configuration;

namespace LegalProcessMonitor.Api.Controllers;

[ApiController]
[Route("api/governanca")]
public sealed class GovernancaController : ControllerBase
{
    private readonly IAtividadeWorkspaceRepository _atividades;
    private readonly IGestaoEscritorioRepository _gestao;
    private readonly ITenantContext _tenantContext;
    private readonly IConfiguration _config;

    public GovernancaController(
        IAtividadeWorkspaceRepository atividades,
        IGestaoEscritorioRepository gestao,
        ITenantContext tenantContext,
        IConfiguration config)
    {
        _atividades = atividades;
        _gestao = gestao;
        _tenantContext = tenantContext;
        _config = config;
    }

    [HttpGet("atividades")]
    [ProducesResponseType(typeof(IReadOnlyList<EventoAtividadeWorkspace>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<EventoAtividadeWorkspace>>> ListarAtividades(
        [FromQuery] int limite = 50,
        CancellationToken ct = default)
    {
        var itens = await _atividades.ListarRecentesAsync(_tenantContext.ResolverTenantIdOuPadrao(), limite, ct);
        return Ok(itens);
    }

    [HttpPost("atividades")]
    [ProducesResponseType(typeof(EventoAtividadeWorkspace), StatusCodes.Status201Created)]
    public async Task<ActionResult<EventoAtividadeWorkspace>> RegistrarAtividade(
        [FromBody] RegistrarAtividadeRequest request,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(request.Acao) || string.IsNullOrWhiteSpace(request.EntidadeTipo))
        {
            return BadRequest(new ProblemDetails { Status = 400, Title = "Campos obrigatórios.", Detail = "Informe acao e entidadeTipo." });
        }

        var ator = User.FindFirstValue(ClaimTypes.Email)
            ?? User.FindFirstValue(ClaimTypes.Name)
            ?? "usuario-workspace";

        var ev = new EventoAtividadeWorkspace(
            Id: Guid.NewGuid().ToString("N")[..16],
            TenantId: _tenantContext.ResolverTenantIdOuPadrao(),
            Ator: ator,
            Acao: request.Acao.Trim(),
            EntidadeTipo: request.EntidadeTipo.Trim(),
            EntidadeId: request.EntidadeId?.Trim(),
            Detalhes: request.Detalhes?.Trim(),
            CriadoEmUtc: DateTime.UtcNow);

        var salvo = await _atividades.RegistrarAsync(ev, ct);
        return CreatedAtAction(nameof(ListarAtividades), salvo);
    }

    /// <summary>
    /// Exportação estruturada LGPD (Art. 18) contendo os dados pessoais e financeiros vinculados a um contato do tenant.
    /// </summary>
    [HttpGet("lgpd/exportar-contato/{contatoId}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ExportarLgpdContato(string contatoId, CancellationToken ct = default)
    {
        var tenantId = _tenantContext.ResolverTenantIdOuPadrao();
        var contato = await _gestao.ObterContatoAsync(tenantId, contatoId, ct);
        if (contato is null)
        {
            return NotFound(new ProblemDetails { Status = 404, Title = "Titular não encontrado neste workspace." });
        }

        var lancamentos = (await _gestao.ListarLancamentosAsync(tenantId, ct: ct))
            .Where(l => string.Equals(l.ContatoId, contatoId, StringComparison.OrdinalIgnoreCase))
            .ToList();

        return Ok(new
        {
            baseLegal = "LGPD (Lei nº 13.709/2018) — Art. 18, II (Acesso e Portabilidade)",
            exportadoEmUtc = DateTime.UtcNow,
            tenantId,
            titular = contato,
            lancamentosVinculados = lancamentos
        });
    }

    /// <summary>
    /// Executa backup consistente online do SQLite via VACUUM INTO com checksum SHA-256.
    /// </summary>
    [HttpPost("backup-sqlite")]
    [Authorize(Roles = PerfisUsuario.Admin)]
    [ProducesResponseType(typeof(ResultadoBackupSqlite), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<ResultadoBackupSqlite>> ExecutarBackupSqlite(CancellationToken ct = default)
    {
        var sqlitePath = _config["Sqlite:DatabasePath"]
            ?? Path.Combine(AppContext.BaseDirectory, "data", "legalmonitor.db");

        var backupDir = Path.Combine(Path.GetDirectoryName(sqlitePath) ?? AppContext.BaseDirectory, "backups");
        Directory.CreateDirectory(backupDir);

        var fileName = $"legalmonitor-backup-{DateTime.UtcNow:yyyyMMdd-HHmmss}.db";
        var destPath = Path.Combine(backupDir, fileName);

        await using (var conn = new SqliteConnection($"Data Source={sqlitePath}"))
        {
            await conn.OpenAsync(ct);
            await using var cmd = conn.CreateCommand();
            cmd.CommandText = $"VACUUM INTO '{destPath.Replace("'", "''")}';";
            await cmd.ExecuteNonQueryAsync(ct);
        }

        var bytes = await System.IO.File.ReadAllBytesAsync(destPath, ct);
        var hash = Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();

        return Ok(new ResultadoBackupSqlite(fileName, bytes.LongLength, hash, DateTime.UtcNow));
    }
}
