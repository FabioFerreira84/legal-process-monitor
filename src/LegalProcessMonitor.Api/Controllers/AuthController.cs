using System;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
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
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace LegalProcessMonitor.Api.Controllers;

[ApiController]
[Route("api/auth")]
public sealed class AuthController : ControllerBase
{
    private readonly IUsuarioRepository _usuarios;
    private readonly IRefreshTokenRepository _refreshTokens;
    private readonly JwtTokenService _jwtService;
    private readonly ITenantContext _tenantContext;
    private readonly IHostEnvironment _env;
    private readonly ILogger<AuthController> _logger;

    public AuthController(
        IUsuarioRepository usuarios,
        IRefreshTokenRepository refreshTokens,
        JwtTokenService jwtService,
        ITenantContext tenantContext,
        IHostEnvironment env,
        ILogger<AuthController> logger)
    {
        _usuarios = usuarios;
        _refreshTokens = refreshTokens;
        _jwtService = jwtService;
        _tenantContext = tenantContext;
        _env = env;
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
        UsuarioPublico Usuario,
        string? RefreshToken = null,
        DateTime? RefreshExpiresAtUtc = null);

    public sealed record RefreshRequest(string RefreshToken);

    public sealed record ForgotPasswordRequest(string Email);

    public sealed record ResetPasswordRequest(string Token, string NovaSenha);

    public sealed record VerifyEmailRequest(string Token);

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
        var (refreshPlain, refreshExp) = await EmitirRefreshTokenAsync(usuario, ct);
        _logger.LogInformation("Login realizado: {UserId} no tenant {TenantId}", usuario.Id, usuario.TenantId);
        return Ok(new AuthResponse(token, expiresAt, UsuarioPublico.DeUsuario(usuario), refreshPlain, refreshExp));
    }

    [HttpPost("refresh")]
    [AllowAnonymous]
    public async Task<IActionResult> Refresh([FromBody] RefreshRequest req, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(req.RefreshToken))
            return Problem(statusCode: StatusCodes.Status400BadRequest, title: "Refresh token obrigatório");

        var hash = HashSha256(req.RefreshToken.Trim());
        var registro = await _refreshTokens.ObterAtivoPorHashAsync(hash, ct);
        if (registro is null)
            return Problem(statusCode: StatusCodes.Status401Unauthorized, title: "Refresh token inválido ou expirado");

        await _refreshTokens.RevogarPorHashAsync(hash, ct);

        var usuario = await _usuarios.ObterPorIdAsync(registro.UsuarioId, ct);
        if (usuario is null)
            return Problem(statusCode: StatusCodes.Status401Unauthorized, title: "Usuário não encontrado");

        var (token, expiresAt) = _jwtService.GerarToken(usuario);
        var (novoRefresh, novoExp) = await EmitirRefreshTokenAsync(usuario, ct);
        return Ok(new AuthResponse(token, expiresAt, UsuarioPublico.DeUsuario(usuario), novoRefresh, novoExp));
    }

    [HttpPost("logout")]
    [AllowAnonymous]
    public async Task<IActionResult> Logout([FromBody] RefreshRequest? req, CancellationToken ct = default)
    {
        if (!string.IsNullOrWhiteSpace(req?.RefreshToken))
        {
            await _refreshTokens.RevogarPorHashAsync(HashSha256(req.RefreshToken.Trim()), ct);
        }
        return NoContent();
    }

    private async Task<(string plain, DateTime expiresAt)> EmitirRefreshTokenAsync(UsuarioSistema usuario, CancellationToken ct)
    {
        var bytes = RandomNumberGenerator.GetBytes(32);
        var plain = Convert.ToBase64String(bytes);
        var hash = HashSha256(plain);
        var exp = DateTime.UtcNow.AddDays(14);
        await _refreshTokens.CriarAsync(usuario.Id, usuario.TenantId, hash, exp, ct);
        return (plain, exp);
    }

    private static string HashSha256(string input)
        => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(input))).ToLowerInvariant();

    [HttpPost("forgot-password")]
    [AllowAnonymous]
    public async Task<IActionResult> ForgotPassword([FromBody] ForgotPasswordRequest req, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(req.Email) || !req.Email.Contains('@'))
            return Problem(statusCode: StatusCodes.Status400BadRequest, title: "E-mail inválido");

        var usuario = await _usuarios.ObterPorEmailAsync(req.Email, ct);
        string? devToken = null;
        if (usuario is not null)
        {
            var plain = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
            var hash = HashSha256(plain);
            await _usuarios.CriarTokenAcaoAsync(usuario.Id, "reset_password", hash, DateTime.UtcNow.AddMinutes(30), ct);
            _logger.LogInformation("Token de redefinição de senha emitido para o usuário {UserId}", usuario.Id);
            if (_env.IsDevelopment()) devToken = plain;
        }

        // Resposta idêntica exista ou não o e-mail (evita enumeração de usuários)
        return Ok(new
        {
            message = "Se o e-mail estiver cadastrado, enviaremos instruções de redefinição.",
            devToken
        });
    }

    [HttpPost("reset-password")]
    [AllowAnonymous]
    public async Task<IActionResult> ResetPassword([FromBody] ResetPasswordRequest req, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(req.Token))
            return Problem(statusCode: StatusCodes.Status400BadRequest, title: "Token obrigatório");

        if (string.IsNullOrWhiteSpace(req.NovaSenha) || req.NovaSenha.Length < 8)
            return Problem(statusCode: StatusCodes.Status400BadRequest, title: "Senha fraca", detail: "A senha deve ter no mínimo 8 caracteres.");

        var userId = await _usuarios.ConsumirTokenAcaoAsync(HashSha256(req.Token.Trim()), "reset_password", ct);
        if (userId is null)
            return Problem(statusCode: StatusCodes.Status400BadRequest, title: "Token inválido ou expirado");

        await _usuarios.AtualizarSenhaAsync(userId, Pbkdf2PasswordHasher.Hash(req.NovaSenha), ct);
        _logger.LogInformation("Senha redefinida com sucesso para o usuário {UserId}", userId);
        return Ok(new { message = "Senha atualizada com sucesso." });
    }

    [HttpPost("request-email-verification")]
    [Authorize]
    public async Task<IActionResult> RequestEmailVerification(CancellationToken ct = default)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(userId))
            return Unauthorized();

        var plain = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
        var hash = HashSha256(plain);
        await _usuarios.CriarTokenAcaoAsync(userId, "verify_email", hash, DateTime.UtcNow.AddHours(24), ct);
        return Ok(new
        {
            message = "Token de verificação de e-mail gerado.",
            devToken = _env.IsDevelopment() ? plain : null
        });
    }

    [HttpPost("verify-email")]
    [AllowAnonymous]
    public async Task<IActionResult> VerifyEmail([FromBody] VerifyEmailRequest req, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(req.Token))
            return Problem(statusCode: StatusCodes.Status400BadRequest, title: "Token obrigatório");

        var userId = await _usuarios.ConsumirTokenAcaoAsync(HashSha256(req.Token.Trim()), "verify_email", ct);
        if (userId is null)
            return Problem(statusCode: StatusCodes.Status400BadRequest, title: "Token inválido ou expirado");

        await _usuarios.MarcarEmailVerificadoAsync(userId, ct);
        return Ok(new { message = "E-mail verificado com sucesso." });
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
