using System;
using System.IO;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using LegalProcessMonitor.Api.Controllers;
using LegalProcessMonitor.Api.Security;
using LegalProcessMonitor.Infrastructure.Repositories;
using LegalProcessMonitor.Infrastructure.Security;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace LegalProcessMonitor.Tests;

public sealed class AuthRecoveryTests : IDisposable
{
    private readonly string _dbPath;
    private readonly string _connString;

    public AuthRecoveryTests()
    {
        _dbPath = Path.Combine(Path.GetTempPath(), $"lex-auth-recovery-{Guid.NewGuid():N}.db");
        _connString = $"Data Source={_dbPath}";
    }

    public void Dispose()
    {
        try { if (File.Exists(_dbPath)) File.Delete(_dbPath); } catch { /* ignore temp cleanup */ }
    }

    private sealed class FakeEnv(string envName) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = envName;
        public string ApplicationName { get; set; } = "LegalProcessMonitor.Tests";
        public string ContentRootPath { get; set; } = Path.GetTempPath();
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }

    private sealed class FakeTenantContext : LegalProcessMonitor.Domain.Interfaces.ITenantContext
    {
        public string? TenantIdAutenticado => "escritorio-teste";
        public string ResolverTenantIdOuPadrao(string tenantPadrao = "escritorio-ferreira") => "escritorio-teste";
    }

    private AuthController CriarController(string envName = "Development", string? userId = null)
    {
        var usuarios = new SqliteUsuarioRepository(_connString);
        var sessoes = new SqliteAlertasESessaoRepositories(_connString);
        var jwt = new JwtSettings { SigningKey = "chave-teste-muito-segura-com-mais-de-32-bytes-ok!" };
        var jwtSvc = new JwtTokenService(jwt, Encoding.UTF8.GetBytes(jwt.SigningKey));
        var ctrl = new AuthController(usuarios, sessoes, jwtSvc, new FakeTenantContext(), new FakeEnv(envName), NullLogger<AuthController>.Instance);

        var http = new DefaultHttpContext();
        if (userId is not null)
        {
            http.User = new ClaimsPrincipal(new ClaimsIdentity(new[]
            {
                new Claim(ClaimTypes.NameIdentifier, userId),
                new Claim(ClaimTypes.Role, "Advogado")
            }, "Test"));
        }
        ctrl.ControllerContext = new ControllerContext { HttpContext = http };
        return ctrl;
    }

    private static string? LerPropriedade(object? value, string prop)
    {
        var json = JsonSerializer.Serialize(value);
        using var doc = JsonDocument.Parse(json);
        return doc.RootElement.TryGetProperty(prop, out var el) && el.ValueKind == JsonValueKind.String
            ? el.GetString()
            : null;
    }

    [Fact]
    public async Task Fluxo_Recuperacao_De_Senha_E_Uso_Unico_Do_Token()
    {
        var ctrl = CriarController("Development");

        var reg = await ctrl.Register(new AuthController.RegisterRequest("adv@teste.com", "Dr. Teste", "SenhaAntiga123!", "escritorio-teste"));
        Assert.IsType<OkObjectResult>(reg);

        // E-mail inexistente devolve 200 sem devToken (evita enumeração)
        var forgotUnknown = Assert.IsType<OkObjectResult>(await ctrl.ForgotPassword(new AuthController.ForgotPasswordRequest("naoexiste@teste.com")));
        Assert.Null(LerPropriedade(forgotUnknown.Value, "devToken"));

        // E-mail existente devolve devToken em Development
        var forgotOk = Assert.IsType<OkObjectResult>(await ctrl.ForgotPassword(new AuthController.ForgotPasswordRequest("adv@teste.com")));
        var token = LerPropriedade(forgotOk.Value, "devToken");
        Assert.False(string.IsNullOrWhiteSpace(token));

        // Redefine a senha com sucesso
        var resetOk = await ctrl.ResetPassword(new AuthController.ResetPasswordRequest(token!, "NovaSenhaForte99!"));
        Assert.IsType<OkObjectResult>(resetOk);

        // Reuso do mesmo token deve falhar (uso único)
        var resetReuse = Assert.IsType<ObjectResult>(await ctrl.ResetPassword(new AuthController.ResetPasswordRequest(token!, "OutraSenha99!")));
        Assert.Equal(StatusCodes.Status400BadRequest, resetReuse.StatusCode);

        // Senha antiga deve falhar; nova deve funcionar
        var loginOld = Assert.IsType<ObjectResult>(await ctrl.Login(new AuthController.LoginRequest("adv@teste.com", "SenhaAntiga123!")));
        Assert.Equal(StatusCodes.Status401Unauthorized, loginOld.StatusCode);
        Assert.IsType<OkObjectResult>(await ctrl.Login(new AuthController.LoginRequest("adv@teste.com", "NovaSenhaForte99!")));
    }

    [Fact]
    public async Task Fluxo_Verificacao_De_Email_Consome_Token_Apenas_Uma_Vez()
    {
        var ctrlReg = CriarController("Development");
        await ctrlReg.Register(new AuthController.RegisterRequest("verif@teste.com", "Dra. Verif", "SenhaSegura123!", "escritorio-teste"));

        var repo = new SqliteUsuarioRepository(_connString);
        var user = await repo.ObterPorEmailAsync("verif@teste.com");
        Assert.NotNull(user);

        var ctrlAuth = CriarController("Development", user!.Id);
        var req = Assert.IsType<OkObjectResult>(await ctrlAuth.RequestEmailVerification());
        var token = LerPropriedade(req.Value, "devToken");
        Assert.False(string.IsNullOrWhiteSpace(token));

        Assert.IsType<OkObjectResult>(await ctrlAuth.VerifyEmail(new AuthController.VerifyEmailRequest(token!)));
        var reuse = Assert.IsType<ObjectResult>(await ctrlAuth.VerifyEmail(new AuthController.VerifyEmailRequest(token!)));
        Assert.Equal(StatusCodes.Status400BadRequest, reuse.StatusCode);
    }

    [Fact]
    public async Task ForgotPassword_Em_Producao_Nunca_Expoe_DevToken()
    {
        var ctrlDev = CriarController("Development");
        await ctrlDev.Register(new AuthController.RegisterRequest("prod@teste.com", "Prod User", "SenhaProd123!", "escritorio-teste"));

        var ctrlProd = CriarController("Production");
        var res = Assert.IsType<OkObjectResult>(await ctrlProd.ForgotPassword(new AuthController.ForgotPasswordRequest("prod@teste.com")));
        Assert.Null(LerPropriedade(res.Value, "devToken"));
    }
}
