using System;
using System.IO;
using System.Threading.Tasks;
using LegalProcessMonitor.Domain.Entities;
using LegalProcessMonitor.Domain.Services;
using LegalProcessMonitor.Infrastructure.Documents;
using LegalProcessMonitor.Infrastructure.Repositories;
using Xunit;

namespace LegalProcessMonitor.Tests;

public sealed class GeradorPecasTests : IDisposable
{
    private readonly string _tempDb = Path.Combine(Path.GetTempPath(), $"lex-polo-{Guid.NewGuid():N}.db");

    public void Dispose()
    {
        if (File.Exists(_tempDb))
        {
            try { File.Delete(_tempDb); } catch { /* ignore */ }
        }
    }

    [Fact]
    public void ListarModelos_FiltraPorPoloAtivoEPassivo()
    {
        var autor = GeradorPecasService.ListarModelos(PoloEscritorio.Autor);
        var reu = GeradorPecasService.ListarModelos(PoloEscritorio.Reu);

        Assert.Contains(autor, m => m.Id == "inicial-civel");
        Assert.DoesNotContain(autor, m => m.Id == "contestacao");

        Assert.Contains(reu, m => m.Id == "contestacao");
        Assert.DoesNotContain(reu, m => m.Id == "inicial-civel");
    }

    [Fact]
    public void Gerar_SubstituiDadosReaisEListaPendentes()
    {
        var contato = new ContatoComercial(
            "c1", "t1", TipoContatoComercial.Cliente, "Maria Silva", "123.456.789-00",
            "maria@cliente.br", "(11) 99999-0000", null, "2101760-84.2025.8.26.0000",
            "Av. Paulista, 1000 — São Paulo/SP", DateTime.UtcNow, DateTime.UtcNow);

        var res = GeradorPecasService.Gerar(
            new GerarPecaRequest("procuracao", PoloEscritorio.Autor, "c1", "2101760-84.2025.8.26.0000", "TJSP", "Agravo", "24ª Câmara"),
            contato,
            null,
            "Ferreira & Associados",
            "OAB/SP 238470");

        Assert.NotNull(res);
        Assert.Contains("Maria Silva", res!.TextoFinal);
        Assert.Contains("123.456.789-00", res.TextoFinal);
        Assert.Contains("Av. Paulista, 1000", res.TextoFinal);
        Assert.Contains("Ferreira & Associados", res.TextoFinal);
        Assert.Empty(res.CamposPendentes);
    }

    [Fact]
    public void OpenXmlPecaExporter_GeraDocxValido()
    {
        var res = GeradorPecasService.Gerar(
            new GerarPecaRequest("contestacao", PoloEscritorio.Reu, NumeroProcesso: "2101760-84.2025.8.26.0000"),
            null, null, "Escritório Teste", "OAB/RJ 252088")!;

        var bytes = OpenXmlPecaExporter.GerarDocx(res);
        Assert.True(bytes.Length > 500);
        // Header ZIP/DOCX PK\x03\x04
        Assert.Equal((byte)'P', bytes[0]);
        Assert.Equal((byte)'K', bytes[1]);
    }

    [Fact]
    public async Task SqlitePoloRepo_PersisteEPermiteAlternarPolo()
    {
        var repo = new SqlitePoloEscritorioRepository($"Data Source={_tempDb};Pooling=False");
        var cnj = "21017608420258260000";

        Assert.Equal(PoloEscritorio.Indefinido, await repo.ObterAsync("t1", cnj));
        await repo.SalvarAsync("t1", cnj, PoloEscritorio.Reu);
        Assert.Equal(PoloEscritorio.Reu, await repo.ObterAsync("t1", cnj));
        Assert.Equal(PoloEscritorio.Indefinido, await repo.ObterAsync("t2", cnj));
    }
}
