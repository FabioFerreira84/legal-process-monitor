using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using LegalProcessMonitor.Domain.Entities;
using LegalProcessMonitor.Domain.Interfaces;
using LegalProcessMonitor.Domain.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace LegalProcessMonitor.Api.Controllers;

public sealed partial class WorkspacesController
{

    [HttpPost("watchlist")]
    public async Task<IActionResult> SalvarWatchlist([FromBody] SalvarWatchlistRequest req, CancellationToken ct = default)
    {
        try
        {
            var tenant = ResolverTenantId();
            var item = new ItemWatchlistTenant(
                TenantId: tenant,
                NumeroProcesso: req.NumeroProcesso,
                Classe: req.Classe,
                OrgaoJulgador: req.OrgaoJulgador,
                Tribunal: req.Tribunal,
                TotalMovimentacoesConhecidas: req.TotalMovimentacoesConhecidas,
                AdicionadoEmUtc: DateTime.UtcNow,
                TemNovidade: req.TemNovidade);

            var salvo = await _workspaceRepository.SalvarItemWatchlistAsync(item, ct);
            return Ok(salvo);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { mensagem = ex.Message });
        }
    }

    [HttpDelete("watchlist/{numeroProcesso}")]
    public async Task<IActionResult> RemoverWatchlist(string numeroProcesso, CancellationToken ct = default)
    {
        try
        {
            var tenant = ResolverTenantId();
            var removido = await _workspaceRepository.RemoverItemWatchlistAsync(tenant, Uri.UnescapeDataString(numeroProcesso), ct);
            return Ok(new { removido });
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { mensagem = ex.Message });
        }
    }

    public sealed record SalvarNotaJuizoRequest(string ChaveUnidade, string ConteudoNota);

    [HttpPut("notas-juizo")]
    public async Task<IActionResult> SalvarNotaJuizo([FromBody] SalvarNotaJuizoRequest req, CancellationToken ct = default)
    {
        try
        {
            var tenant = ResolverTenantId();
            var salvo = await _workspaceRepository.SalvarNotaJuizoAsync(new NotaJuizoTenant(
                TenantId: tenant,
                ChaveUnidade: req.ChaveUnidade,
                ConteudoNota: req.ConteudoNota,
                AtualizadoEmUtc: DateTime.UtcNow), ct);

            return Ok(salvo);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { mensagem = ex.Message });
        }
    }

    public sealed record CriarSuspensaoLocalRequest(string DataIso, string Descricao, string ComarcaOuTribunal = "TJSP");

    [HttpPost("suspensoes")]
    public async Task<IActionResult> AdicionarSuspensaoLocal([FromBody] CriarSuspensaoLocalRequest req, CancellationToken ct = default)
    {
        try
        {
            var tenant = ResolverTenantId();
            if (!DateOnly.TryParse(req.DataIso, CultureInfo.InvariantCulture, DateTimeStyles.None, out var data))
            {
                return BadRequest(new { mensagem = "Data de suspensão inválida. Use o formato YYYY-MM-DD." });
            }

            if (string.IsNullOrWhiteSpace(req.Descricao))
            {
                return BadRequest(new { mensagem = "Informe a descrição/ato normativo da suspensão (ex: Provimento CSM ou Feriado Municipal)." });
            }

            var suspensao = new SuspensaoForenseLocal(
                Id: Guid.NewGuid().ToString("N"),
                TenantId: tenant,
                Data: data,
                Descricao: req.Descricao.Trim(),
                ComarcaOuTribunal: string.IsNullOrWhiteSpace(req.ComarcaOuTribunal) ? "TJSP" : req.ComarcaOuTribunal.Trim().ToUpperInvariant(),
                CriadoEmUtc: DateTime.UtcNow);

            var salva = await _workspaceRepository.AdicionarSuspensaoLocalAsync(suspensao, ct);
            return Ok(salva);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { mensagem = ex.Message });
        }
    }

    [HttpDelete("suspensoes/{id}")]
    public async Task<IActionResult> RemoverSuspensaoLocal(string id, CancellationToken ct = default)
    {
        try
        {
            var tenant = ResolverTenantId();
            var removido = await _workspaceRepository.RemoverSuspensaoLocalAsync(tenant, id, ct);
            return Ok(new { removido });
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { mensagem = ex.Message });
        }
    }

    public sealed record SalvarTarefaKanbanRequest(
        string? Id,
        string NumeroProcesso,
        string Titulo,
        string? Descricao,
        string? Responsavel,
        StatusTarefaColuna Coluna,
        PrioridadeTarefa Prioridade,
        string PrazoFatalIso,
        int DiasPrazo = 15,
        bool PrazoEmDobro = false,
        string? NumeroProtocolo = null);

}
