using System;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using LegalProcessMonitor.Domain.Entities;
using Microsoft.IdentityModel.Tokens;

namespace LegalProcessMonitor.Api.Security;

public sealed class JwtTokenService
{
    private readonly JwtSettings _settings;
    private readonly byte[] _signingKey;

    public JwtTokenService(JwtSettings settings, byte[] signingKey)
    {
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _signingKey = signingKey ?? throw new ArgumentNullException(nameof(signingKey));
    }

    public (string Token, DateTime ExpiresAtUtc) GerarToken(UsuarioSistema usuario)
    {
        var now = DateTime.UtcNow;
        var expires = now.AddMinutes(_settings.ExpirationMinutes);

        var claims = new[]
        {
            new Claim(JwtRegisteredClaimNames.Sub, usuario.Id),
            new Claim(ClaimTypes.NameIdentifier, usuario.Id),
            new Claim(JwtRegisteredClaimNames.Email, usuario.Email),
            new Claim(ClaimTypes.Name, usuario.Nome),
            new Claim(ClaimTypes.Role, usuario.Role),
            new Claim("tenant_id", usuario.TenantId),
            new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString("N"))
        };

        var credentials = new SigningCredentials(
            new SymmetricSecurityKey(_signingKey),
            SecurityAlgorithms.HmacSha256);

        var token = new JwtSecurityToken(
            issuer: _settings.Issuer,
            audience: _settings.Audience,
            claims: claims,
            notBefore: now,
            expires: expires,
            signingCredentials: credentials);

        return (new JwtSecurityTokenHandler().WriteToken(token), expires);
    }
}
