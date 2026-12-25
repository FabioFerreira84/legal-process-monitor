using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using LegalProcessMonitor.Domain.Entities;
using LegalProcessMonitor.Domain.Services;
using LegalProcessMonitor.Infrastructure.Repositories;
using Xunit;

namespace LegalProcessMonitor.Tests;

public sealed class AlertasESessaoTests : IDisposable
{
    private readonly string _tempDbPath;
    private readonly string _connStr;

    public AlertasESessaoTests()
    {
        _tempDbPath = Path.Combine(Path.GetTempPath(), $"lex-sec-{Guid.NewGuid():N}.db");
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
    public void DiffMovimentacoes_RetornaApenasNovas()
    {
        var antiga = new Movimentacao
        {
            DataHora = new DateTime(2026, 3, 1),
            Titulo = "Distribuição",
            Descricao = "Distribuído por sorteio"
        };
        var nova = new Movimentacao
        {
            DataHora = new DateTime(2026, 3, 5),
            Titulo = "Intimação",
            Descricao = "Publicado no DJEN"
        };

        var diff = DiffMovimentacoesService.Calcular(new[] { antiga }, new[] { antiga, nova });
        Assert.Equal(1, diff.TotalAnteriores);
        Assert.Equal(2, diff.TotalAtuais);
        Assert.Single(diff.NovasMovimentacoes);
        Assert.Equal("Intimação", diff.NovasMovimentacoes[0].Titulo);
    }

    [Fact]
    public async Task RegrasAlertaDjen_CrudIsoladoPorTenant()
    {
        var repo = new SqliteAlertasESessaoRepositories(_connStr);
        await repo.AdicionarAsync(new RegraAlertaDjen("r1", "t1", "liminar", "TJSP", "Alta", true, DateTime.UtcNow));

        Assert.Single(await repo.ListarAsync("t1"));
        Assert.Empty(await repo.ListarAsync("t2"));
        Assert.True(await repo.RemoverAsync("t1", "r1"));
        Assert.Empty(await repo.ListarAsync("t1"));
    }

    [Fact]
    public async Task RefreshToken_CicloRotacaoERevogacao()
    {
        var repo = new SqliteAlertasESessaoRepositories(_connStr);
        await repo.CriarAsync("u1", "t1", "hash-abc", DateTime.UtcNow.AddDays(7));

        var ativo = await repo.ObterAtivoPorHashAsync("hash-abc");
        Assert.NotNull(ativo);
        Assert.Equal("u1", ativo!.UsuarioId);

        Assert.True(await repo.RevogarPorHashAsync("hash-abc"));
        Assert.Null(await repo.ObterAtivoPorHashAsync("hash-abc"));
    }
}
