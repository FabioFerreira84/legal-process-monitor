using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using LegalProcessMonitor.Domain.Entities;
using LegalProcessMonitor.Domain.Services;
using LegalProcessMonitor.Infrastructure.Repositories;
using Xunit;

namespace LegalProcessMonitor.Tests;

public sealed class ProdutividadeTpuIcsTests : IDisposable
{
    private readonly string _tempDbPath;
    private readonly string _connStr;

    public ProdutividadeTpuIcsTests()
    {
        _tempDbPath = Path.Combine(Path.GetTempPath(), $"lex-prod-{Guid.NewGuid():N}.db");
        _connStr = $"Data Source={_tempDbPath};Pooling=False";
    }

    public void Dispose()
    {
        if (File.Exists(_tempDbPath))
        {
            try { File.Delete(_tempDbPath); } catch { /* ignore */ }
        }
    }

    [Fact]
    public async Task VisoesSalvas_Crud_IsoladoPorTenantEUsuario()
    {
        var repo = new SqliteProdutividadeRepository(_connStr);
        var v = await repo.SalvarVisaoAsync(new VisaoSalvaUsuario(
            "v1", "escritorio-a", "user-1", "inbox", "Urgentes TJSP", "{\"tribunal\":\"TJSP\"}", DateTime.UtcNow));

        var listA = await repo.ListarVisoesAsync("escritorio-a", "user-1", "inbox");
        var listB = await repo.ListarVisoesAsync("escritorio-b", "user-1", "inbox");

        Assert.Single(listA);
        Assert.Equal(v.Id, listA[0].Id);
        Assert.Empty(listB);

        Assert.True(await repo.RemoverVisaoAsync("escritorio-a", "user-1", "v1"));
        Assert.Empty(await repo.ListarVisoesAsync("escritorio-a", "user-1", "inbox"));
    }

    [Fact]
    public async Task NotasInternas_PreservaHistoricoDeVersoes()
    {
        var repo = new SqliteProdutividadeRepository(_connStr);
        var cnj = "21017608420258260000";

        var criada = await repo.CriarNotaProcessoAsync("t1", cnj, "dr.fabio@escritorio.br", "Primeira análise");
        Assert.Equal(1, criada.Versao);

        var atualizada = await repo.AtualizarNotaProcessoAsync("t1", criada.Id, "dra.ana@escritorio.br", "Segunda análise revisada");
        Assert.NotNull(atualizada);
        Assert.Equal(2, atualizada!.Versao);

        var hist = await repo.ListarHistoricoNotaAsync("t1", criada.Id);
        Assert.Equal(2, hist.Count);
        Assert.Equal(2, hist[0].Versao);
        Assert.Equal("Segunda análise revisada", hist[0].Conteudo);
        Assert.Equal(1, hist[1].Versao);
        Assert.Equal("Primeira análise", hist[1].Conteudo);
    }

    [Fact]
    public void CatalogoChecklistTpu_RetornaRequisitosOficiais()
    {
        var agravo = CatalogoChecklistTpu.ObterPorClasse(202);
        Assert.NotNull(agravo);
        Assert.Contains(agravo!.Itens, i => i.BaseLegal.Contains("1.017"));
        Assert.Null(CatalogoChecklistTpu.ObterPorClasse(999999));
    }

    [Fact]
    public void GeradorCalendarioIcs_ContemAlarmesD2ED1()
    {
        var calc = CalculadoraPrazoForense.Calcular(
            dataMarco: new DateOnly(2026, 3, 2),
            diasPrazoBase: 15,
            ehDisponibilizacaoDjen: true,
            prazoEmDobro: false,
            siglaTribunal: "TJSP");
        var ics = GeradorCalendarioIcs.GerarEventoPrazoFatal("2101760-84.2025.8.26.0000", "Agravo", "24ª Câmara", calc);

        Assert.Contains("BEGIN:VCALENDAR", ics);
        Assert.Contains("TRIGGER:-P2D", ics);
        Assert.Contains("TRIGGER:-P1D", ics);
        Assert.Contains("2101760-84.2025.8.26.0000", ics);
    }

    [Fact]
    public async Task TpuImportarLote_UpsertAtualizaCatalogo()
    {
        var repo = new SqliteTpuCatalogRepository(_connStr);
        var antes = await repo.ContarAsync();

        var importados = await repo.ImportarLoteAsync(new List<ItemTabelaTpu>
        {
            new(99901, TipoTabelaTpu.Classe, "Classe Teste Importada", null),
            new(99902, TipoTabelaTpu.Assunto, "Assunto Teste Importado", null)
        });

        Assert.Equal(2, importados);
        Assert.Equal(antes + 2, await repo.ContarAsync());

        var achado = await repo.ObterPorCodigoAsync(99901, TipoTabelaTpu.Classe);
        Assert.NotNull(achado);
        Assert.Equal("Classe Teste Importada", achado!.Nome);
    }

    [Fact]
    public void MotorRecomendacaoTese_AplicaBonusPorCodigoTpu()
    {
        var proc = new Processo
        {
            NumeroCnjFormatado = "2101760-84.2025.8.26.0000",
            NumeroCnjLimpo = "21017608420258260000",
            Tribunal = "TJSP",
            Classe = "Agravo de Instrumento",
            Assunto = "Posse",
            Status = "Ativo"
        };

        var teses = new List<TeseJuridicaTenant>
        {
            new(
                Id: "tese-tpu",
                TenantId: "t1",
                Titulo: "Tese para Classe 202 (Agravo)",
                AreaDireito: "Processo Civil",
                EventosGatilho: new[] { "202" },
                FundamentacaoLegal: "Art. 1.015 CPC",
                PrecedenteChave: "STJ",
                ModeloArgumentacao: "Modelo",
                TotalUsos: 0,
                UltimoProcessoAplicado: null,
                AtualizadoEmUtc: DateTime.UtcNow)
        };

        var semTpu = MotorRecomendacaoTese.RecomendarParaProcesso(proc, teses);
        var comTpu = MotorRecomendacaoTese.RecomendarParaProcesso(proc, teses, codigosTpuProcesso: new[] { 202 });

        Assert.True(comTpu[0].ScoreAderencia >= semTpu[0].ScoreAderencia);
        Assert.Contains("TPU 202", comTpu[0].TermosDetectadosNoProcesso);
    }
}
