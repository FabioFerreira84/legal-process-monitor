using System;
using System.Security.Cryptography;
using System.Text;

namespace LegalProcessMonitor.Api.Security;

public sealed class JwtSettings
{
    public const string SectionName = "Jwt";

    public string Issuer { get; set; } = "LegalProcessMonitor";
    public string Audience { get; set; } = "LegalProcessMonitor.Clients";
    public string SigningKey { get; set; } = string.Empty;
    public int ExpirationMinutes { get; set; } = 120;

    public byte[] ObterChaveAssinatura(bool isProduction)
    {
        var key = !string.IsNullOrWhiteSpace(SigningKey)
            ? SigningKey.Trim()
            : Environment.GetEnvironmentVariable("JWT_SIGNING_KEY")?.Trim() ?? string.Empty;

        if (key.Length >= 32)
            return Encoding.UTF8.GetBytes(key);

        if (isProduction)
            throw new InvalidOperationException("Em produção, configure Jwt:SigningKey ou a variável de ambiente JWT_SIGNING_KEY com pelo menos 32 caracteres.");

        // Chave efêmera CSPRNG somente para desenvolvimento/testes (nunca hardcoded no código)
        return EphemeralDevKey.Value;
    }

    private static readonly Lazy<byte[]> EphemeralDevKey = new(() => RandomNumberGenerator.GetBytes(64));
}
