using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Xunit;

namespace LegalProcessMonitor.Tests;

public sealed class SecurityRbacIntegrationTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;

    public SecurityRbacIntegrationTests(WebApplicationFactory<Program> factory)
    {
        _factory = factory.WithWebHostBuilder(b => b.UseEnvironment("Development"));
    }

    [Fact]
    public async Task BackupSqlite_SemToken_DeveRetornar401()
    {
        using var client = _factory.CreateClient();
        var resp = await client.PostAsync("/api/governanca/backup-sqlite", null);
        Assert.Equal(HttpStatusCode.Unauthorized, resp.StatusCode);
    }

    [Fact]
    public async Task TpuImportar_SemToken_DeveRetornar401()
    {
        using var client = _factory.CreateClient();
        var resp = await client.PostAsJsonAsync("/api/tpu/importar", new[]
        {
            new { codigo = 99999, tipo = 0, nome = "Teste" }
        });
        Assert.Equal(HttpStatusCode.Unauthorized, resp.StatusCode);
    }

    [Fact]
    public async Task Healthz_DeveRetornar200()
    {
        using var client = _factory.CreateClient();
        var resp = await client.GetAsync("/healthz");
        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
    }

    [Fact]
    public async Task CadastrosCnpj_Invalido_DeveRetornar400ProblemDetails()
    {
        using var client = _factory.CreateClient();
        var resp = await client.GetAsync("/api/cadastros/cnpj/123");
        Assert.Equal(HttpStatusCode.BadRequest, resp.StatusCode);
        var body = await resp.Content.ReadAsStringAsync();
        Assert.Contains("CNPJ inv", body);
    }

    [Fact]
    public async Task TpuImportar_ComoAdvogado_DeveRetornar403Forbidden()
    {
        using var client = _factory.CreateClient();
        var reg = await client.PostAsJsonAsync("/api/auth/register", new
        {
            email = $"adv-{System.Guid.NewGuid():N}@lexferreira.test",
            nome = "Advogado Teste",
            senha = "Password123!",
            tenantId = "tenant-rbac-teste",
            role = "Advogado"
        });
        Assert.Equal(HttpStatusCode.OK, reg.StatusCode);
        using var doc = JsonDocument.Parse(await reg.Content.ReadAsStringAsync());
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", doc.RootElement.GetProperty("token").GetString());

        var resp = await client.PostAsJsonAsync("/api/tpu/importar", new[]
        {
            new { codigo = 99999, tipo = 0, nome = "Teste" }
        });
        Assert.Equal(HttpStatusCode.Forbidden, resp.StatusCode);
    }

    [Fact]
    public async Task ChecklistTpu202_DeveRetornar200()
    {
        using var client = _factory.CreateClient();
        var resp = await client.GetAsync("/api/produtividade/checklists-tpu/202");
        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        var body = await resp.Content.ReadAsStringAsync();
        Assert.Contains("Agravo de Instrumento", body);
    }
}
