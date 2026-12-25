using System;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using FluentAssertions;
using LegalProcessMonitor.Infrastructure.Connectors.Jurisprudencia;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Logging.Abstractions;

namespace LegalProcessMonitor.Tests;

public class JurisprudenciaTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly HttpClient _client;

    public JurisprudenciaTests(WebApplicationFactory<Program> factory)
    {
        _client = factory.CreateClient();
    }

    private sealed class StubHandler(Func<HttpRequestMessage, HttpResponseMessage> handler) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => Task.FromResult(handler(request));
    }

    [Fact]
    public async Task Connector_DeveParsearJsonDjenELimparHtmlEFiltrarTribunal()
    {
        Uri? capturedUri = null;
        var json = """
        {
          "count": 1,
          "items": [
            {
              "id": 99881,
              "siglaTribunal": "STJ",
              "numeroprocessocommascara": "0001234-55.2025.3.00.0000",
              "nomeOrgao": "TERCEIRA TURMA",
              "nomeClasse": "Recurso Especial",
              "data_disponibilizacao": "2026-11-10",
              "texto": "<p><strong>EMENTA:</strong> Prescrição   intercorrente reconhecida.</p>",
              "link": "https://comunicaapi.pje.jus.br/item/99881"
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

        var connector = new DjenJurisprudenciaConnector(http, NullLogger<DjenJurisprudenciaConnector>.Instance);
        var res = await connector.BuscarAsync("prescrição intercorrente", "stj", 5);

        capturedUri!.Query.Should().Contain("siglaTribunal=STJ");
        capturedUri.Query.Should().Contain("itensPorPagina=5");
        res.TotalEncontrado.Should().Be(1);
        res.Itens.Should().HaveCount(1);
        res.Itens[0].Tribunal.Should().Be("STJ");
        res.Itens[0].EmentaResumo.Should().Be("EMENTA: Prescrição intercorrente reconhecida.");
        res.Itens[0].DataPublicacao.Should().Be(new DateOnly(2026, 11, 10));
        res.Aviso.Should().BeNull();
    }

    [Fact]
    public async Task Connector_QuandoFonteFalhar_DeveRetornarVazioComAvisoSemInventarDados()
    {
        var http = new HttpClient(new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.ServiceUnavailable)));
        var connector = new DjenJurisprudenciaConnector(http, NullLogger<DjenJurisprudenciaConnector>.Instance);

        var res = await connector.BuscarAsync("dano moral", "TJSP", 10);

        res.Itens.Should().BeEmpty();
        res.TotalEncontrado.Should().Be(0);
        res.Aviso.Should().Contain("503");
    }

    [Fact]
    public async Task Endpoint_TermoCurto_DeveRetornarProblemDetails400()
    {
        var resp = await _client.GetAsync("/api/jurisprudencia/buscar?termo=ab");

        resp.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        resp.Content.Headers.ContentType?.MediaType.Should().Be("application/problem+json");
    }
}
