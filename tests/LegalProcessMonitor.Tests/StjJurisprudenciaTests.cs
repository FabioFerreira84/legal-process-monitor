using System;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using FluentAssertions;
using LegalProcessMonitor.Infrastructure.Connectors.Jurisprudencia;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace LegalProcessMonitor.Tests;

public class StjJurisprudenciaTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly HttpClient _client;

    public StjJurisprudenciaTests(WebApplicationFactory<Program> factory)
    {
        _client = factory.CreateClient();
    }

    private sealed class StubHandler(Func<HttpRequestMessage, HttpResponseMessage> handler) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => Task.FromResult(handler(request));
    }

    [Fact]
    public async Task StjConnector_DeveNormalizarOrgaoEParsarMetadados()
    {
        Uri? capturedUri = null;
        var json = """
        {
          "count": 1,
          "items": [
            {
              "id": 77112,
              "numeroprocessocommascara": "0009999-11.2025.3.00.0000",
              "nomeOrgao": "SEGUNDA SEÇÃO",
              "nomeClasse": "Recurso Especial",
              "data_disponibilizacao": "2026-12-10",
              "texto": "<p><strong>EMENTA:</strong> Tema repetitivo   STJ.</p>",
              "link": "https://comunicaapi.pje.jus.br/item/77112"
            }
          ]
        }
        """;

        var http = new HttpClient(new StubHandler(req =>
        {
            capturedUri = req.RequestUri;
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(json, Encoding.UTF8, "application/json")
            };
        }));

        var connector = new StjJurisprudenciaConnector(http, NullLogger<StjJurisprudenciaConnector>.Instance);
        var res = await connector.BuscarAsync("tema repetitivo", limite: 5);

        connector.CodigoFonte.Should().Be("STJ");
        capturedUri!.Query.Should().Contain("siglaTribunal=STJ");
        res.Itens.Should().HaveCount(1);
        res.Itens[0].Id.Should().Be("stj-77112");
        res.Itens[0].OrgaoJulgador.Should().Be("STJ — SEGUNDA SEÇÃO");
        res.Itens[0].EmentaResumo.Should().Be("EMENTA: Tema repetitivo STJ.");
    }

    [Fact]
    public async Task EndpointFontes_DeveListarDjenEStj()
    {
        var resp = await _client.GetAsync("/api/jurisprudencia/fontes");
        resp.StatusCode.Should().Be(HttpStatusCode.OK);

        using var doc = await JsonDocument.ParseAsync(await resp.Content.ReadAsStreamAsync());
        var fontes = doc.RootElement.GetProperty("fontes").EnumerateArray();
        var lista = new System.Collections.Generic.List<string>();
        foreach (var el in fontes) lista.Add(el.GetString() ?? "");

        lista.Should().Contain("DJEN").And.Contain("STJ");
    }

    [Fact]
    public async Task EndpointBuscar_FonteInvalida_DeveRetornarProblemDetails400()
    {
        var resp = await _client.GetAsync("/api/jurisprudencia/buscar?termo=dano+moral&fonte=INVALIDA");
        resp.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        resp.Content.Headers.ContentType?.MediaType.Should().Be("application/problem+json");
    }
}
