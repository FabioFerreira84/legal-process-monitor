using System;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using FluentAssertions;
using LegalProcessMonitor.Domain.Entities;
using LegalProcessMonitor.Domain.Services;
using LegalProcessMonitor.Infrastructure.Connectors.Cadastros;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace LegalProcessMonitor.Tests;

public class BrasilApiTagsGargalosTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;

    public BrasilApiTagsGargalosTests(WebApplicationFactory<Program> factory)
    {
        _factory = factory;
    }

    private sealed class StubHandler(Func<HttpRequestMessage, HttpResponseMessage> handler) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => Task.FromResult(handler(request));
    }

    [Fact]
    public async Task BrasilApiConnector_DeveParsearCnpjECep()
    {
        var cnpjJson = """{"razao_social":"EMPRESA TESTE LTDA","nome_fantasia":"TESTE","descricao_situacao_cadastral":"ATIVA","municipio":"RIO DE JANEIRO","uf":"RJ","cep":"20040020"}""";
        var cepJson = """{"street":"Av. Rio Branco","neighborhood":"Centro","city":"Rio de Janeiro","state":"RJ"}""";

        var http = new HttpClient(new StubHandler(req =>
        {
            var body = req.RequestUri!.AbsolutePath.Contains("cnpj") ? cnpjJson : cepJson;
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
        }));

        var connector = new BrasilApiConnector(http, NullLogger<BrasilApiConnector>.Instance);
        var cnpj = await connector.ConsultarCnpjAsync("12.345.678/0001-95");
        var cep = await connector.ConsultarCepAsync("20040-020");

        cnpj!.RazaoSocial.Should().Be("EMPRESA TESTE LTDA");
        cnpj.Uf.Should().Be("RJ");
        cep!.Cidade.Should().Be("Rio de Janeiro");
        cep.Logradouro.Should().Be("Av. Rio Branco");
    }

    [Fact]
    public async Task ProcessoTags_CrudCompleto()
    {
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-Tenant-Id", "tenant-tags-teste");
        const string cnj = "0000001-73.2023.8.26.0100";

        var create = await client.PostAsJsonAsync($"/api/processos/{cnj}/tags", new CriarTagRequest("Urgente", "#dc2626"));
        create.StatusCode.Should().Be(HttpStatusCode.Created);
        var tag = await create.Content.ReadFromJsonAsync<ProcessoTag>();
        tag!.Nome.Should().Be("Urgente");

        var list = await client.GetFromJsonAsync<ProcessoTag[]>($"/api/processos/{cnj}/tags");
        list.Should().Contain(t => t.Id == tag.Id);

        var del = await client.DeleteAsync($"/api/processos/{cnj}/tags/{tag.Id}");
        del.StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    [Fact]
    public void CalculadoraJurimetria_DeveDetectarProcessosParadosEGargaloPorOrgao()
    {
        var refUtc = new DateTime(2026, 12, 25, 0, 0, 0, DateTimeKind.Utc);
        var processos = new[]
        {
            new Processo
            {
                NumeroCnjFormatado = "0000001-73.2023.8.26.0100",
                Tribunal = "TJSP",
                OrgaoJulgador = "1ª Vara Cível",
                DataDistribuicao = refUtc.AddDays(-300),
                Movimentacoes = [new() { DataHora = refUtc.AddDays(-120), Titulo = "Conclusos" }]
            },
            new Processo
            {
                NumeroCnjFormatado = "0000002-58.2023.8.26.0100",
                Tribunal = "TJSP",
                OrgaoJulgador = "2ª Vara Cível",
                DataDistribuicao = refUtc.AddDays(-60),
                Movimentacoes = [new() { DataHora = refUtc.AddDays(-10), Titulo = "Despacho" }]
            }
        };

        var rel = CalculadoraJurimetriaDuracao.Calcular(processos, diasLimiteParado: 90, referenciaUtc: refUtc);
        rel.PorOrgaoJulgador.Should().NotBeNull();
        rel.PorOrgaoJulgador![0].Grupo.Should().Be("1ª Vara Cível");
        rel.ProcessosParados.Should().ContainSingle(p => p.NumeroCnjFormatado == "0000001-73.2023.8.26.0100" && p.DiasSemMovimentacao == 120);
    }
}
