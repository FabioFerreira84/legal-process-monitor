using System;
using System.IO;
using System.Net;
using System.Net.Http.Json;
using System.Threading.Tasks;
using FluentAssertions;
using LegalProcessMonitor.Domain.Entities;
using LegalProcessMonitor.Domain.ValueObjects;
using LegalProcessMonitor.Infrastructure.Repositories;
using Microsoft.AspNetCore.Mvc.Testing;
using Xunit;

namespace LegalProcessMonitor.Tests;

public class TpuAndCnjTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;

    public TpuAndCnjTests(WebApplicationFactory<Program> factory)
    {
        _factory = factory;
    }

    [Fact]
    public void NumeroProcessoCnj_DeveExtrairDescricaoJusticaECodigoRamo()
    {
        var cnj = NumeroProcessoCnj.Criar("0000001-73.2023.8.26.0100");
        cnj.SiglaTribunal.Should().Be("TJSP");
        cnj.DescricaoJustica.Should().Be("Justiça Estadual");
        cnj.CodigoRamoTribunal.Should().Be("8.26");

        NumeroProcessoCnj.IdentificarSiglaTribunal(9, 13).Should().Be("TJMMG");
        NumeroProcessoCnj.IdentificarSiglaTribunal(9, 21).Should().Be("TJMRS");
        NumeroProcessoCnj.IdentificarSiglaTribunal(9, 26).Should().Be("TJMSP");
        NumeroProcessoCnj.IdentificarSiglaTribunal(7, 1).Should().Be("CJM01");
        NumeroProcessoCnj.IdentificarSiglaTribunal(6, 19).Should().Be("TRE19");
        NumeroProcessoCnj.IdentificarDescricaoJustica(9).Should().Be("Justiça Militar Estadual");
    }

    [Fact]
    public async Task SqliteTpuCatalogRepository_DeveBuscarSemAcentoEPorCodigo()
    {
        var tempDb = Path.Combine(Path.GetTempPath(), $"tpu_test_{Guid.NewGuid():N}.db");
        try
        {
            var repo = new SqliteTpuCatalogRepository($"Data Source={tempDb};Pooling=False");

            var total = await repo.ContarAsync();
            total.Should().BeGreaterThan(50);

            var porTexto = await repo.BuscarAsync("indenizacao", TipoTabelaTpu.Assunto);
            porTexto.Should().Contain(x => x.Codigo == 7768 && x.Nome.Contains("Dano Moral"));

            var porCodigo = await repo.ObterPorCodigoAsync(202, TipoTabelaTpu.Classe);
            porCodigo.Should().NotBeNull();
            porCodigo!.Nome.Should().Be("Agravo de Instrumento");

            var mov = await repo.ObterPorCodigoAsync(848, TipoTabelaTpu.Movimento);
            mov.Should().NotBeNull();
            mov!.Nome.Should().Be("Trânsito em julgado");
        }
        finally
        {
            if (File.Exists(tempDb)) File.Delete(tempDb);
        }
    }

    [Fact]
    public async Task ApiTpuBuscar_DeveRetornarItensEValidarTipoInvalido()
    {
        var client = _factory.CreateClient();

        var okResp = await client.GetAsync("/api/tpu/buscar?termo=agravo&tipo=Classe");
        okResp.StatusCode.Should().Be(HttpStatusCode.OK);
        var payload = await okResp.Content.ReadFromJsonAsync<ResultadoBuscaTpu>();
        payload.Should().NotBeNull();
        payload!.TotalEncontrado.Should().BeGreaterThan(0);
        payload.Itens.Should().Contain(i => i.Codigo == 202);

        var badResp = await client.GetAsync("/api/tpu/buscar?tipo=Inexistente");
        badResp.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        var notFoundResp = await client.GetAsync("/api/tpu/9999999");
        notFoundResp.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }
}
