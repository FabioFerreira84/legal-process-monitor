using System;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading.Tasks;
using FluentAssertions;
using LegalProcessMonitor.Infrastructure.Security;
using Microsoft.AspNetCore.Mvc.Testing;

namespace LegalProcessMonitor.Tests;

public class AuthAndObservabilityTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly HttpClient _client;

    public AuthAndObservabilityTests(WebApplicationFactory<Program> factory)
    {
        _client = factory.CreateClient();
    }

    [Fact]
    public void Pbkdf2PasswordHasher_DeveGerarSaltUnicoEValidarCorretamente()
    {
        var hash1 = Pbkdf2PasswordHasher.Hash("SenhaForte#2026");
        var hash2 = Pbkdf2PasswordHasher.Hash("SenhaForte#2026");

        hash1.Should().NotBe(hash2);
        Pbkdf2PasswordHasher.Verify("SenhaForte#2026", hash1).Should().BeTrue();
        Pbkdf2PasswordHasher.Verify("SenhaErrada#2026", hash1).Should().BeFalse();
        Pbkdf2PasswordHasher.Verify("qualquer", "hash-corrompido").Should().BeFalse();
    }

    [Fact]
    public async Task CorrelationId_DeveGerarEEcoarHeaderNaResposta()
    {
        var respAuto = await _client.GetAsync("/healthz");
        respAuto.Headers.Contains("X-Correlation-Id").Should().BeTrue();

        using var req = new HttpRequestMessage(HttpMethod.Get, "/healthz");
        req.Headers.Add("X-Correlation-Id", "req-claro-test-001");
        var respEcho = await _client.SendAsync(req);
        respEcho.Headers.GetValues("X-Correlation-Id").Should().Contain("req-claro-test-001");
    }

    [Fact]
    public async Task Me_SemToken_DeveRetornar401()
    {
        var resp = await _client.GetAsync("/api/auth/me");
        resp.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task RegisterLoginMeEAntiIdor_DeveValidarFluxoCompleto()
    {
        var unique = Guid.NewGuid().ToString("N")[..10];
        var email = $"adv-{unique}@lexferreira.example";
        var tenant = $"escritorio-{unique}";

        var regResp = await _client.PostAsJsonAsync("/api/auth/register", new
        {
            email,
            nome = "Advogada Teste",
            senha = "Password#2026",
            tenantId = tenant,
            role = "Advogado"
        });
        regResp.StatusCode.Should().Be(HttpStatusCode.OK);
        var regJson = await regResp.Content.ReadFromJsonAsync<JsonElement>();
        regJson.GetProperty("usuario").TryGetProperty("passwordHash", out _).Should().BeFalse();

        // Duplicado deve retornar 409 Conflict
        var dupResp = await _client.PostAsJsonAsync("/api/auth/register", new
        {
            email,
            nome = "Duplicada",
            senha = "Password#2026",
            tenantId = tenant
        });
        dupResp.StatusCode.Should().Be(HttpStatusCode.Conflict);

        // Senha errada deve retornar 401
        var badLogin = await _client.PostAsJsonAsync("/api/auth/login", new { email, senha = "WrongPassword1" });
        badLogin.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        // Login válido
        var okLogin = await _client.PostAsJsonAsync("/api/auth/login", new { email, senha = "Password#2026" });
        okLogin.StatusCode.Should().Be(HttpStatusCode.OK);
        var loginJson = await okLogin.Content.ReadFromJsonAsync<JsonElement>();
        var token = loginJson.GetProperty("token").GetString()!;

        // Anti-IDOR: mesmo enviando X-Tenant-Id forjado, /me DEVE retornar o tenantId do JWT
        using var meReq = new HttpRequestMessage(HttpMethod.Get, "/api/auth/me");
        meReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        meReq.Headers.Add("X-Tenant-Id", "outro-escritorio-invasor");
        var meResp = await _client.SendAsync(meReq);
        meResp.StatusCode.Should().Be(HttpStatusCode.OK);
        var meJson = await meResp.Content.ReadFromJsonAsync<JsonElement>();
        meJson.GetProperty("tenantId").GetString().Should().Be(tenant);

        // RBAC: perfil Advogado não pode listar usuários (403 Forbidden)
        using var rbacReq = new HttpRequestMessage(HttpMethod.Get, "/api/auth/usuarios");
        rbacReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        (await _client.SendAsync(rbacReq)).StatusCode.Should().Be(HttpStatusCode.Forbidden);

        // Admin do mesmo tenant pode listar usuários (200 OK)
        var adminEmail = $"admin-{unique}@lexferreira.example";
        var adminReg = await _client.PostAsJsonAsync("/api/auth/register", new
        {
            email = adminEmail,
            nome = "Admin Teste",
            senha = "Password#2026",
            tenantId = tenant,
            role = "Admin"
        });
        adminReg.StatusCode.Should().Be(HttpStatusCode.OK);
        var adminToken = (await adminReg.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("token").GetString()!;

        using var adminReq = new HttpRequestMessage(HttpMethod.Get, "/api/auth/usuarios");
        adminReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", adminToken);
        var adminResp = await _client.SendAsync(adminReq);
        adminResp.StatusCode.Should().Be(HttpStatusCode.OK);
    }
}
