using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http.Json;
using System.Threading.Tasks;
using FluentAssertions;
using LegalProcessMonitor.Domain.Entities;
using LegalProcessMonitor.Domain.Services;
using Microsoft.AspNetCore.Mvc.Testing;
using Xunit;

namespace LegalProcessMonitor.Tests;

public class JurimetriaDuracaoTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;

    public JurimetriaDuracaoTests(WebApplicationFactory<Program> factory)
    {
        _factory = factory;
    }

    [Fact]
    public void Calcular_DeveComputarMediaMedianaMinMaxEUsarCodigoTpuFinal()
    {
        var baseDate = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var processos = new List<Processo>
        {
            new()
            {
                Tribunal = "TJSP",
                Classe = "Agravo de Instrumento",
                DataDistribuicao = baseDate,
                Movimentacoes =
                [
                    new() { DataHora = baseDate.AddDays(100), Titulo = "Julgamento", CodigoNacional = 193 },
                    new() { DataHora = baseDate.AddDays(140), Titulo = "Juntada de aviso" }
                ]
            },
            new()
            {
                Tribunal = "TJSP",
                Classe = "Agravo de Instrumento",
                DataDistribuicao = baseDate,
                Movimentacoes =
                [
                    new() { DataHora = baseDate.AddDays(200), Titulo = "Trânsito em julgado", CodigoNacional = 848 }
                ]
            },
            new()
            {
                Tribunal = "TJRJ",
                Classe = "Apelação Cível",
                DataDistribuicao = baseDate,
                Movimentacoes =
                [
                    new() { DataHora = baseDate.AddDays(300), Titulo = "Acórdão publicado" }
                ]
            }
        };

        var rel = CalculadoraJurimetriaDuracao.Calcular(processos);

        rel.TotalProcessosAnalisados.Should().Be(3);
        rel.TotalComDuracaoMensuravel.Should().Be(3);
        rel.MediaGeralDias.Should().Be(200);
        rel.MedianaGeralDias.Should().Be(200);
        rel.AvisoAmostra.Should().Contain("Amostra pequena");
        rel.PorTribunal.Should().Contain(t => t.Grupo == "TJSP" && t.TotalProcessosAmostra == 2 && t.MediaDias == 150 && t.MedianaDias == 150 && t.MinDias == 100 && t.MaxDias == 200);
        rel.PorClasse.Should().Contain(c => c.Grupo == "Apelação Cível" && c.TotalProcessosAmostra == 1 && c.MediaDias == 300);
    }

    [Fact]
    public void Calcular_ListaVazia_DeveRetornarAvisoSemInventarDados()
    {
        var rel = CalculadoraJurimetriaDuracao.Calcular(Array.Empty<Processo>());

        rel.TotalProcessosAnalisados.Should().Be(0);
        rel.TotalComDuracaoMensuravel.Should().Be(0);
        rel.MediaGeralDias.Should().BeNull();
        rel.MedianaGeralDias.Should().BeNull();
        rel.PorTribunal.Should().BeEmpty();
        rel.AvisoAmostra.Should().NotBeNullOrWhiteSpace();
    }

    [Fact]
    public async Task EndpointJurimetriaDuracao_DeveResponder200()
    {
        var client = _factory.CreateClient();
        var resp = await client.GetAsync("/api/jurimetria/duracao");

        resp.StatusCode.Should().Be(HttpStatusCode.OK);
        var rel = await resp.Content.ReadFromJsonAsync<RelatorioJurimetriaDuracao>();
        rel.Should().NotBeNull();
        rel!.Metodologia.Should().Contain("Dias corridos");
    }
}
