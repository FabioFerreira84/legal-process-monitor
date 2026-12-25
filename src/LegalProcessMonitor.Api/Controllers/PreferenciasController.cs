using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Claims;
using System.Threading;
using System.Threading.Tasks;
using LegalProcessMonitor.Domain.Entities;
using LegalProcessMonitor.Domain.Interfaces;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace LegalProcessMonitor.Api.Controllers;

[ApiController]
[Route("api/preferencias")]
public sealed class PreferenciasController : ControllerBase
{
    private static readonly string[] MenuPadrao = ["dossie", "inbox", "prazos", "contatos", "financeiro", "base"];
    private static readonly HashSet<string> ItensValidos = new(MenuPadrao, StringComparer.OrdinalIgnoreCase);

    private readonly IPreferenciasUsuarioRepository _repository;
    private readonly ITenantContext _tenantContext;

    public PreferenciasController(
        IPreferenciasUsuarioRepository repository,
        ITenantContext tenantContext)
    {
        _repository = repository;
        _tenantContext = tenantContext;
    }

    [HttpGet]
    [ProducesResponseType(typeof(PreferenciasUsuario), StatusCodes.Status200OK)]
    public async Task<ActionResult<PreferenciasUsuario>> Obter(CancellationToken ct = default)
    {
        var tenantId = _tenantContext.ResolverTenantIdOuPadrao();
        var usuarioChave = ObterUsuarioChave();

        var salvo = await _repository.ObterAsync(tenantId, usuarioChave, ct);
        if (salvo is not null)
        {
            return Ok(salvo);
        }

        return Ok(new PreferenciasUsuario(
            TenantId: tenantId,
            UsuarioChave: usuarioChave,
            TelaInicial: "dossie",
            OrdemMenuSidebar: MenuPadrao,
            ItensMenuOcultos: [],
            AtualizadoEmUtc: DateTime.UtcNow));
    }

    [HttpPut]
    [ProducesResponseType(typeof(PreferenciasUsuario), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<PreferenciasUsuario>> Salvar(
        [FromBody] AtualizarPreferenciasRequest request,
        CancellationToken ct = default)
    {
        var tela = string.IsNullOrWhiteSpace(request.TelaInicial)
            ? "dossie"
            : request.TelaInicial.Trim().ToLowerInvariant();

        if (!ItensValidos.Contains(tela))
        {
            return BadRequest(new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "Tela inicial inválida.",
                Detail = $"Use um dos valores: {string.Join(", ", MenuPadrao)}."
            });
        }

        var ordem = (request.OrdemMenuSidebar ?? MenuPadrao)
            .Select(x => x.Trim().ToLowerInvariant())
            .Where(ItensValidos.Contains)
            .Distinct()
            .ToList();

        foreach (var item in MenuPadrao)
        {
            if (!ordem.Contains(item)) ordem.Add(item);
        }

        var ocultos = (request.ItensMenuOcultos ?? [])
            .Select(x => x.Trim().ToLowerInvariant())
            .Where(x => ItensValidos.Contains(x) && x != "dossie")
            .Distinct()
            .ToList();

        var prefs = new PreferenciasUsuario(
            TenantId: _tenantContext.ResolverTenantIdOuPadrao(),
            UsuarioChave: ObterUsuarioChave(),
            TelaInicial: tela,
            OrdemMenuSidebar: ordem,
            ItensMenuOcultos: ocultos,
            AtualizadoEmUtc: DateTime.UtcNow);

        await _repository.SalvarAsync(prefs, ct);
        return Ok(prefs);
    }

    private string ObterUsuarioChave()
    {
        var sub = User.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? User.FindFirstValue("sub");
        return string.IsNullOrWhiteSpace(sub) ? "default" : sub.Trim();
    }
}
