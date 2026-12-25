using System;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Testing;

namespace LegalProcessMonitor.Tests;

public class ApiKeysAndAssistantTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly HttpClient _client;

    public ApiKeysAndAssistantTests(WebApplicationFactory<Program> factory)
    {
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task ApiKey_E_AssistenteComCitacao_DeveIsolarPorTenantERevogar()
    {
        var tenant = $"ak-{Guid.NewGuid():N}"[..12];

        // Cria contato nesse tenant
        using var contatoReq = new HttpRequestMessage(HttpMethod.Post, "/api/gestao/contatos")
        {
            Content = JsonContent.Create(new
            {
                tipo = 0,
                nome = "Omega Energia Solar",
                numeroProcessoPrincipal = "1234567-89.2026.8.19.0001"
            })
        };
        contatoReq.Headers.Add("X-Tenant-Id", tenant);
        (await _client.SendAsync(contatoReq)).StatusCode.Should().Be(HttpStatusCode.OK);

        // Cria API Key
        using var keyReq = new HttpRequestMessage(HttpMethod.Post, "/api/api-keys")
        {
            Content = JsonContent.Create(new { nome = "Integracao ERP" })
        };
        keyReq.Headers.Add("X-Tenant-Id", tenant);
        var keyResp = await _client.SendAsync(keyReq);
        keyResp.StatusCode.Should().Be(HttpStatusCode.OK);
        var keyJson = await keyResp.Content.ReadFromJsonAsync<JsonElement>();
        var keyId = keyJson.GetProperty("id").GetString()!;
        var rawKey = keyJson.GetProperty("chaveUnica").GetString()!;
        rawKey.Should().StartWith("lf_live_");

        // Listagem não expõe chave completa
        using var listReq = new HttpRequestMessage(HttpMethod.Get, "/api/api-keys");
        listReq.Headers.Add("X-Tenant-Id", tenant);
        var listJson = await (await _client.SendAsync(listReq)).Content.ReadFromJsonAsync<JsonElement>();
        listJson.GetArrayLength().Should().Be(1);
        listJson[0].TryGetProperty("chaveUnica", out _).Should().BeFalse();

        // Consulta com fonte real via X-Api-Key
        using var askHit = new HttpRequestMessage(HttpMethod.Post, "/api/assistente/consultar")
        {
            Content = JsonContent.Create(new { pergunta = "Omega Energia" })
        };
        askHit.Headers.Add("X-Api-Key", rawKey);
        var hitJson = await (await _client.SendAsync(askHit)).Content.ReadFromJsonAsync<JsonElement>();
        hitJson.GetProperty("encontrouFontes").GetBoolean().Should().BeTrue();
        hitJson.GetProperty("citacoes").GetArrayLength().Should().BeGreaterThanOrEqualTo(1);

        // Consulta sem fonte -> zero alucinação
        using var askMiss = new HttpRequestMessage(HttpMethod.Post, "/api/assistente/consultar")
        {
            Content = JsonContent.Create(new { pergunta = "xyztermoinexistente999" })
        };
        askMiss.Headers.Add("X-Api-Key", rawKey);
        var missJson = await (await _client.SendAsync(askMiss)).Content.ReadFromJsonAsync<JsonElement>();
        missJson.GetProperty("encontrouFontes").GetBoolean().Should().BeFalse();
        missJson.GetProperty("citacoes").GetArrayLength().Should().Be(0);

        // Revoga API Key -> X-Api-Key passa a retornar 401
        using var revReq = new HttpRequestMessage(HttpMethod.Delete, $"/api/api-keys/{keyId}");
        revReq.Headers.Add("X-Tenant-Id", tenant);
        (await _client.SendAsync(revReq)).StatusCode.Should().Be(HttpStatusCode.OK);

        using var afterRev = new HttpRequestMessage(HttpMethod.Post, "/api/assistente/consultar")
        {
            Content = JsonContent.Create(new { pergunta = "Omega Energia" })
        };
        afterRev.Headers.Add("X-Api-Key", rawKey);
        (await _client.SendAsync(afterRev)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }
}
