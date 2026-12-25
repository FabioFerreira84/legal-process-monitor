using System;
using System.Security.Claims;
using System.Threading;
using System.Threading.Tasks;
using LegalProcessMonitor.Api.Security;
using LegalProcessMonitor.Domain.Entities;
using LegalProcessMonitor.Domain.Interfaces;
using LegalProcessMonitor.Infrastructure.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging;

namespace LegalProcessMonitor.Api.Controllers;

[ApiController]
[Route("api/auth")]
public sealed class AuthController : ControllerBase
{
    private readonly IUsuarioRepository _usuarios;
    private readonly JwtTokenService _jwtService;
    private readonly ITenantContext _tenantContext;
    private readonly ILogger<AuthController> _logger;

    public AuthController(
        IUsuarioRepository usuarios,
        JwtTokenService jwtService,
        ITenantContext tenantContext,
        ILogger<AuthController> logger)
    {
        _usuarios = usuarios;
        _jwtService = jwtService;
        _tenantContext = tenantContext;
        _logger = logger;
    }

    public sealed record RegisterRequest(
        string Email,
        string Nome,
        string Senha,
        string TenantId,
        string? Role = null);

    public sealed record LoginRequest(string Email, string Senha);

    public sealed record AuthResponse(
        string Token,
        DateTime ExpiresAtUtc,
        UsuarioPublico Usuario);

    [HttpPost("register")]
    [AllowAnonymous]
    public async Task<IActionResult> Register([FromBody] RegisterRequest req, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(req.Email) || !req.Email.Contains('@'))
            return Problem(statusCode: StatusCodes.Status400BadRequest, title: "E-mail inválido");

        if (string.IsNullOrWhiteSpace(req.Nome) || req.Nome.Trim().Length < 2)
            return Problem(statusCode: StatusCodes.Status400BadRequest, title: "Nome obrigatório");

        if (string.IsNullOrWhiteSpace(req.Senha) || req.Senha.Length < 8)
            return Problem(statusCode: StatusCodes.Status400BadRequest, title: "Senha fraca", detail: "A senha deve ter no mínimo 8 caracteres.");

        var role = string.IsNullOrWhiteSpace(req.Role) ? PerfisUsuario.Advogado : req.Role.Trim();
        if (!PerfisUsuario.EhValido(role))
            return Problem(statusCode: StatusCodes.Status400BadRequest, title: "Perfil inválido", detail: "Perfis válidos: Admin, Advogado, Estagiario.");

        string tenantNormalizado;
        try
        {
            tenantNormalizado = TenantValidador.NormalizarEValidar(req.TenantId);
        }
        catch (ArgumentException ex)
        {
            return Problem(statusCode: StatusCodes.Status400BadRequest, title: "TenantId inválido", detail: ex.Message);
        }

        var emailNorm = req.Email.Trim().ToLowerInvariant();
        if (await _usuarios.ObterPorEmailAsync(emailNorm, ct) is not null)
            return Problem(statusCode: StatusCodes.Status409Conflict, title: "E-mail já cadastrado");

        var usuario = new UsuarioSistema(
            Id: string.Empty,
            TenantId: tenantNormalizado,
            Email: emailNorm,
            Nome: req.Nome.Trim(),
            Role: role,
            PasswordHash: Pbkdf2PasswordHasher.Hash(req.Senha),
            CriadoEmUtc: DateTime.UtcNow);

        try
        {
            var criado = await _usuarios.CriarAsync(usuario, ct);
            var (token, expiresAt) = _jwtService.GerarToken(criado);

            _logger.LogInformation("Usuário registrado com sucesso: {UserId} no tenant {TenantId} ({Role})", criado.Id, criado.TenantId, criado.Role);
            return Ok(new AuthResponse(token, expiresAt, UsuarioPublico.DeUsuario(criado)));
        }
        catch (SqliteException ex) when (ex.SqliteErrorCode == 19)
        {
            return Problem(statusCode: StatusCodes.Status409Conflict, title: "E-mail já cadastrado");
        }
    }

    [HttpPost("login")]
    [AllowAnonymous]
    public async Task<IActionResult> Login([FromBody] LoginRequest req, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(req.Email) || string.IsNullOrWhiteSpace(req.Senha))
            return Problem(statusCode: StatusCodes.Status400BadRequest, title: "Credenciais obrigatórias");

        var usuario = await _usuarios.ObterPorEmailAsync(req.Email, ct);
        if (usuario is null || !Pbkdf2PasswordHasher.Verify(req.Senha, usuario.PasswordHash))
        {
            _logger.LogWarning("Tentativa de login inválida para o e-mail {Email}", req.Email.Trim().ToLowerInvariant());
            return Problem(statusCode: StatusCodes.Status401Unauthorized, title: "Credenciais inválidas");
        }

        var (token, expiresAt) = _jwtService.GerarToken(usuario);
        _logger.LogInformation("Login realizado: {UserId} no tenant {TenantId}", usuario.Id, usuario.TenantId);
        return Ok(new AuthResponse(token, expiresAt, UsuarioPublico.DeUsuario(usuario)));
    }

    [HttpGet("me")]
    [Authorize]
    public IActionResult Me()
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty;
        var email = User.FindFirstValue(ClaimTypes.Email) ?? string.Empty;
        var nome = User.FindFirstValue(ClaimTypes.Name) ?? string.Empty;
        var role = User.FindFirstValue(ClaimTypes.Role) ?? string.Empty;
        var tenantId = _tenantContext.ResolverTenantIdOuPadrao();

        return Ok(new
        {
            id = userId,
            email,
            nome,
            role,
            tenantId
        });
    }

    [HttpGet("usuarios")]
    [Authorize(Roles = PerfisUsuario.Admin)]
    public async Task<IActionResult> ListarUsuariosDoTenant(CancellationToken ct = default)
    {
        var tenantId = _tenantContext.ResolverTenantIdOuPadrao();
        var lista = await _usuarios.ListarPorTenantAsync(tenantId, ct);
        return Ok(lista);
    }
}
