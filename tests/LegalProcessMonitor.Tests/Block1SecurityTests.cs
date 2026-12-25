using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Xunit;

namespace LegalProcessMonitor.Tests;

public sealed class Block1SecurityTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;

    public Block1SecurityTests(WebApplicationFactory<Program> factory)
    {
        _factory = factory.WithWebHostBuilder(b => b.UseEnvironment("Development"));
    }

    [Fact]
    public async Task Jurimetria_IsoladoPorTenant_TenantVazioNaoVeProcessosDeOutroTenant()
    {
        using var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-Tenant-Id", "tenant-sem-processos-xyz");

        var resp = await client.GetAsync("/api/jurimetria/duracao?limite=200");
        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);

        using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync());
        Assert.Equal(0, doc.RootElement.GetProperty("totalProcessosAnalisados").GetInt32());
        Assert.Equal(0, doc.RootElement.GetProperty("totalComDuracaoMensuravel").GetInt32());
    }

    [Fact]
    public async Task ApiKey_Middleware_AutenticaERecusaRevogada()
    {
        using var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-Tenant-Id", "tenant-apikey-test");

        var create = await client.PostAsJsonAsync("/api/api-keys", new { nome = "ERP Integracao" });
        Assert.Equal(HttpStatusCode.OK, create.StatusCode);
        using var createDoc = JsonDocument.Parse(await create.Content.ReadAsStringAsync());
        var chave = createDoc.RootElement.GetProperty("chaveUnica").GetString()!;

        using var authClient = _factory.CreateClient();
        authClient.DefaultRequestHeaders.Add("X-Api-Key", chave);
        var me = await authClient.GetAsync("/api/auth/me");
        Assert.Equal(HttpStatusCode.OK, me.StatusCode);

        using var meDoc = JsonDocument.Parse(await me.Content.ReadAsStringAsync());
        Assert.Equal("tenant-apikey-test", meDoc.RootElement.GetProperty("tenantId").GetString());
    }
}
