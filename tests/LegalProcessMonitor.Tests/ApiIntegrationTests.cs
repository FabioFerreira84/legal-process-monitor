using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Testing;

namespace LegalProcessMonitor.Tests;

public class ApiIntegrationTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly HttpClient _client;

    public ApiIntegrationTests(WebApplicationFactory<Program> factory)
    {
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task Healthz_DeveRetornarHealthyESecurityHeaders()
    {
        var response = await _client.GetAsync("/healthz");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Headers.GetValues("X-Content-Type-Options").Should().Contain("nosniff");
        response.Headers.GetValues("X-Frame-Options").Should().Contain("DENY");

        var json = await response.Content.ReadFromJsonAsync<JsonElement>();
        json.GetProperty("status").GetString().Should().Be("healthy");
        json.GetProperty("service").GetString().Should().Be("LegalProcessMonitor.Api");
        json.TryGetProperty("watchlistDemoItens", out _).Should().BeFalse();
    }

    [Fact]
    public async Task CalcularPrazo_DataInvalida_DeveRetornarProblemDetails400()
    {
        var response = await _client.GetAsync("/api/processos/calcular-prazo?dataMarco=invalida&diasUteis=15");

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        response.Content.Headers.ContentType?.MediaType.Should().Be("application/problem+json");
    }

    [Fact]
    public async Task CalcularPrazo_DiasUteisForaDaFaixa_DeveRetornarProblemDetails400()
    {
        var response = await _client.GetAsync("/api/processos/calcular-prazo?dataMarco=2026-06-01&diasUteis=999");

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        response.Content.Headers.ContentType?.MediaType.Should().Be("application/problem+json");
    }

    [Fact]
    public async Task CalcularPrazo_Valido_DeveRetornar200()
    {
        var response = await _client.GetAsync("/api/processos/calcular-prazo?dataMarco=2026-06-01&diasUteis=15&tribunal=TJSP");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task ExportarIcs_DataInvalida_DeveRetornarProblemDetails400SemFallbackSilencioso()
    {
        var response = await _client.GetAsync("/api/processos/0001234-55.2026.8.26.0100/exportar-ics?dataMarco=invalida&diasUteis=15");

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        response.Content.Headers.ContentType?.MediaType.Should().Be("application/problem+json");
    }

    [Fact]
    public async Task ExportarIcs_DiasUteisForaDaFaixa_DeveRetornarProblemDetails400()
    {
        var response = await _client.GetAsync("/api/processos/0001234-55.2026.8.26.0100/exportar-ics?dataMarco=2026-06-01&diasUteis=500");

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        response.Content.Headers.ContentType?.MediaType.Should().Be("application/problem+json");
    }

    [Fact]
    public async Task ObterProcesso_CnjInvalido_DeveRetornarProblemDetails400()
    {
        var response = await _client.GetAsync("/api/processos/123");

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        response.Content.Headers.ContentType?.MediaType.Should().Be("application/problem+json");
    }
}
