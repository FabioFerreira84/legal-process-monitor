using System;
using System.IO;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading.Tasks;
using FluentAssertions;
using LegalProcessMonitor.Domain.Entities;
using LegalProcessMonitor.Infrastructure.Repositories;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;

namespace LegalProcessMonitor.Tests;

public class StatusLinkTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly HttpClient _client;

    public StatusLinkTests(WebApplicationFactory<Program> factory)
    {
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task CriarConsultarERevogar_DeveProtegerDadosEInvalidarToken()
    {
        var tenant = $"sl-{Guid.NewGuid():N}"[..12];

        using var createReq = new HttpRequestMessage(HttpMethod.Post, "/api/status-links")
        {
            Content = JsonContent.Create(new
            {
                numeroProcesso = "2101760-84.2025.8.26.0000",
                tribunal = "TJSP",
                classe = "Agravo de Instrumento",
                statusAtual = "Concluso para julgamento",
                resumoSimples = "Seu recurso está aguardando decisão da Câmara.",
                validadeDias = 7
            })
        };
        createReq.Headers.Add("X-Tenant-Id", tenant);

        var createResp = await _client.SendAsync(createReq);
        createResp.StatusCode.Should().Be(HttpStatusCode.OK);
        var created = await createResp.Content.ReadFromJsonAsync<JsonElement>();
        var id = created.GetProperty("id").GetString()!;
        var token = created.GetProperty("tokenUnico").GetString()!;
        token.Length.Should().BeGreaterThanOrEqualTo(40);
        created.GetProperty("mensagemWhatsApp").GetString().Should().Contain("2101760-84.2025.8.26.0000");

        // Listagem administrativa NÃO pode expor token nem hash
        using var listReq = new HttpRequestMessage(HttpMethod.Get, "/api/status-links");
        listReq.Headers.Add("X-Tenant-Id", tenant);
        var listJson = await (await _client.SendAsync(listReq)).Content.ReadFromJsonAsync<JsonElement>();
        listJson.GetArrayLength().Should().Be(1);
        listJson[0].TryGetProperty("tokenUnico", out _).Should().BeFalse();
        listJson[0].TryGetProperty("tokenHash", out _).Should().BeFalse();

        // Consulta pública válida: NÃO deve expor tenantId
        var pubResp = await _client.GetAsync($"/api/publico/status/{token}");
        pubResp.StatusCode.Should().Be(HttpStatusCode.OK);
        var pubJson = await pubResp.Content.ReadFromJsonAsync<JsonElement>();
        pubJson.GetProperty("statusAtual").GetString().Should().Be("Concluso para julgamento");
        pubJson.TryGetProperty("tenantId", out _).Should().BeFalse();

        // Token inválido -> 404
        (await _client.GetAsync("/api/publico/status/token-inexistente-com-tamanho-minimo-123456")).StatusCode
            .Should().Be(HttpStatusCode.NotFound);

        // Revogação -> consulta pública passa a retornar 404 imediatamente
        using var delReq = new HttpRequestMessage(HttpMethod.Delete, $"/api/status-links/{id}");
        delReq.Headers.Add("X-Tenant-Id", tenant);
        (await _client.SendAsync(delReq)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await _client.GetAsync($"/api/publico/status/{token}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task LinkExpirado_DeveRetornarNull()
    {
        var dbPath = Path.Combine(Path.GetTempPath(), $"sl_exp_{Guid.NewGuid():N}.db");
        try
        {
            var repo = new SqliteStatusLinkRepository($"Data Source={dbPath}");
            await repo.CriarAsync(new StatusLinkProcesso(
                Id: string.Empty,
                TenantId: "tenant-exp",
                NumeroProcesso: "0001234-55.2026.8.26.0100",
                Tribunal: "TJSP",
                Classe: "Ação Cível",
                StatusAtual: "Aguardando",
                ResumoSimples: "Resumo",
                CriadoEmUtc: DateTime.UtcNow.AddDays(-10),
                ExpiraEmUtc: DateTime.UtcNow.AddMinutes(-5),
                RevogadoEmUtc: null),
                tokenHashSha256: "hash-expirado-teste");

            (await repo.ObterAtivoPorTokenHashAsync("hash-expirado-teste")).Should().BeNull();
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            if (File.Exists(dbPath)) File.Delete(dbPath);
        }
    }
}
