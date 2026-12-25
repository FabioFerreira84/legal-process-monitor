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

    [Fact]
    public async Task ExportarPdf_Valido_DeveRetornarPdfReal()
    {
        var response = await _client.GetAsync("/api/processos/2101760-84.2025.8.26.0000/exportar-pdf?dataMarco=2026-06-01&diasUteis=15&tribunal=TJSP&classe=Agravo");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Content.Headers.ContentType?.MediaType.Should().Be("application/pdf");

        var bytes = await response.Content.ReadAsByteArrayAsync();
        bytes.Length.Should().BeGreaterThan(1000);
        System.Text.Encoding.ASCII.GetString(bytes, 0, 5).Should().Be("%PDF-");
    }

    [Fact]
    public async Task ExportarPdf_DataInvalida_DeveRetornarProblemDetails400()
    {
        var response = await _client.GetAsync("/api/processos/2101760-84.2025.8.26.0000/exportar-pdf?dataMarco=invalida&diasUteis=15");

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        response.Content.Headers.ContentType?.MediaType.Should().Be("application/problem+json");
    }

    [Fact]
    public async Task Gestao_FluxoCompletoContatoLancamentoEResumo_DeveFuncionarIsoladoPorTenant()
    {
        var tenant = $"test-{Guid.NewGuid():N}"[..16];
        using var reqContato = new HttpRequestMessage(HttpMethod.Post, "/api/gestao/contatos")
        {
            Content = JsonContent.Create(new
            {
                tipo = 0,
                nome = "Cliente Teste Integracao",
                documento = "11.111.111/0001-11",
                email = "cliente@teste.example",
                numeroProcessoPrincipal = "2101760-84.2025.8.26.0000"
            })
        };
        reqContato.Headers.Add("X-Tenant-Id", tenant);
        var respContato = await _client.SendAsync(reqContato);
        respContato.StatusCode.Should().Be(HttpStatusCode.OK);
        var contatoJson = await respContato.Content.ReadFromJsonAsync<JsonElement>();
        var contatoId = contatoJson.GetProperty("id").GetString()!;

        using var reqLanc = new HttpRequestMessage(HttpMethod.Post, "/api/gestao/lancamentos")
        {
            Content = JsonContent.Create(new
            {
                tipo = 0,
                status = 1,
                descricao = "Honorarios teste",
                valor = 5000m,
                dataVencimentoIso = "2026-12-20",
                categoria = "Honorários",
                contatoId,
                numeroProcesso = "2101760-84.2025.8.26.0000"
            })
        };
        reqLanc.Headers.Add("X-Tenant-Id", tenant);
        var respLanc = await _client.SendAsync(reqLanc);
        respLanc.StatusCode.Should().Be(HttpStatusCode.OK);
        var lancJson = await respLanc.Content.ReadFromJsonAsync<JsonElement>();
        var lancId = lancJson.GetProperty("id").GetString()!;

        using var reqResumo = new HttpRequestMessage(HttpMethod.Get, "/api/gestao/resumo-financeiro");
        reqResumo.Headers.Add("X-Tenant-Id", tenant);
        var respResumo = await _client.SendAsync(reqResumo);
        respResumo.StatusCode.Should().Be(HttpStatusCode.OK);
        var resumo = await respResumo.Content.ReadFromJsonAsync<JsonElement>();
        resumo.GetProperty("totalReceitasPagas").GetDecimal().Should().Be(5000m);
        resumo.GetProperty("totalClientes").GetInt32().Should().Be(1);

        using var delLanc = new HttpRequestMessage(HttpMethod.Delete, $"/api/gestao/lancamentos/{lancId}");
        delLanc.Headers.Add("X-Tenant-Id", tenant);
        (await _client.SendAsync(delLanc)).StatusCode.Should().Be(HttpStatusCode.OK);

        using var delContato = new HttpRequestMessage(HttpMethod.Delete, $"/api/gestao/contatos/{contatoId}");
        delContato.Headers.Add("X-Tenant-Id", tenant);
        (await _client.SendAsync(delContato)).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Gestao_LancamentoValorNegativo_DeveRetornarProblemDetails400()
    {
        var response = await _client.PostAsJsonAsync("/api/gestao/lancamentos", new
        {
            tipo = 0,
            status = 0,
            descricao = "Valor invalido",
            valor = -10m,
            dataVencimentoIso = "2026-12-20"
        });

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        response.Content.Headers.ContentType?.MediaType.Should().Be("application/problem+json");
    }

    [Fact]
    public async Task Gestao_RentabilidadePorProcesso_DeveCalcularMargemLiquidaEPercentual()
    {
        var tenant = $"rent-{Guid.NewGuid():N}"[..16];
        var cnj = "2101760-84.2025.8.26.0000";

        using var reqRec = new HttpRequestMessage(HttpMethod.Post, "/api/gestao/lancamentos")
        {
            Content = JsonContent.Create(new
            {
                tipo = 0,
                status = 1,
                descricao = "Honorários recebidos",
                valor = 8000m,
                dataVencimentoIso = "2026-12-10",
                numeroProcesso = cnj
            })
        };
        reqRec.Headers.Add("X-Tenant-Id", tenant);
        var recId = (await (await _client.SendAsync(reqRec)).Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetString()!;

        using var reqDesp = new HttpRequestMessage(HttpMethod.Post, "/api/gestao/lancamentos")
        {
            Content = JsonContent.Create(new
            {
                tipo = 1,
                status = 1,
                descricao = "Custas periciais",
                valor = 2000m,
                dataVencimentoIso = "2026-12-12",
                numeroProcesso = cnj
            })
        };
        reqDesp.Headers.Add("X-Tenant-Id", tenant);
        var despId = (await (await _client.SendAsync(reqDesp)).Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetString()!;

        using var reqRent = new HttpRequestMessage(HttpMethod.Get, "/api/gestao/rentabilidade");
        reqRent.Headers.Add("X-Tenant-Id", tenant);
        var respRent = await _client.SendAsync(reqRent);
        respRent.StatusCode.Should().Be(HttpStatusCode.OK);
        var items = await respRent.Content.ReadFromJsonAsync<JsonElement>();
        items.GetArrayLength().Should().Be(1);
        var item = items[0];
        item.GetProperty("numeroProcesso").GetString().Should().Be(cnj);
        item.GetProperty("margemRealizada").GetDecimal().Should().Be(6000m);
        item.GetProperty("percentualMargemRealizada").GetDecimal().Should().Be(75m);

        using var del1 = new HttpRequestMessage(HttpMethod.Delete, $"/api/gestao/lancamentos/{recId}");
        del1.Headers.Add("X-Tenant-Id", tenant);
        await _client.SendAsync(del1);

        using var del2 = new HttpRequestMessage(HttpMethod.Delete, $"/api/gestao/lancamentos/{despId}");
        del2.Headers.Add("X-Tenant-Id", tenant);
        await _client.SendAsync(del2);
    }
}
