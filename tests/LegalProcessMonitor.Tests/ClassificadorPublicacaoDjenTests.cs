using System;
using LegalProcessMonitor.Domain.Services;
using Xunit;

namespace LegalProcessMonitor.Tests;

public sealed class ClassificadorPublicacaoDjenTests
{
    [Fact]
    public void Classificar_ReplicaComPrazoExplicito_ExtraiDiasECalculaDataFatal()
    {
        var r = ClassificadorPublicacaoDjen.Classificar(
            "Fica a parte autora intimada para apresentar réplica no prazo de 15 dias úteis.",
            new DateOnly(2026, 3, 2),
            "TJSP");

        Assert.Equal("Réplica à Contestação", r.TipoAto);
        Assert.Equal("Alta", r.Urgencia);
        Assert.Equal(15, r.PrazoDiasExtraido);
        Assert.True(r.PrazoEmDiasUteis);
        Assert.NotNull(r.DataTermoFatalSugerida);
    }

    [Fact]
    public void Classificar_DecisaoComLiminarSemPrazo_NaoInventaPrazo()
    {
        var r = ClassificadorPublicacaoDjen.Classificar(
            "Indefiro a tutela de urgência requerida na inicial por ausência de prova inequívoca.");

        Assert.Equal("Decisão / Tutela ou Constrição", r.TipoAto);
        Assert.Equal("Critica", r.Urgencia);
        Assert.Null(r.PrazoDiasExtraido);
        Assert.Null(r.DataTermoFatalSugerida);
    }

    [Fact]
    public void Classificar_Sentenca_ClassificaComoCritica()
    {
        var r = ClassificadorPublicacaoDjen.Classificar("Julgo procedente em parte o pedido autoral.");
        Assert.Equal("Sentença", r.TipoAto);
        Assert.Equal("Critica", r.Urgencia);
    }

    [Fact]
    public void Classificar_PagamentoArt523_IdentificaMultaEHonorarios()
    {
        var r = ClassificadorPublicacaoDjen.Classificar(
            "Intime-se o executado para pagamento em até 15 (quinze) dias úteis nos termos do art. 523 do CPC.");

        Assert.Equal("Intimação para Pagamento (Art. 523 CPC)", r.TipoAto);
        Assert.Equal(15, r.PrazoDiasExtraido);
    }
}
