using System.Net;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Testing;
using Xunit;

namespace LegalProcessMonitor.Tests;

public class ExportacoesTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;

    public ExportacoesTests(WebApplicationFactory<Program> factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Exportacoes_ExcelEWord_DevemRetornarOoxmlValido()
    {
        var client = _factory.CreateClient();

        var xlsxContatos = await client.GetAsync("/api/exportacoes/contatos.xlsx");
        xlsxContatos.StatusCode.Should().Be(HttpStatusCode.OK);
        xlsxContatos.Content.Headers.ContentType?.MediaType.Should().Be("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet");
        var bytesContatos = await xlsxContatos.Content.ReadAsByteArrayAsync();
        bytesContatos.Length.Should().BeGreaterThan(200);
        bytesContatos[0].Should().Be((byte)'P');
        bytesContatos[1].Should().Be((byte)'K');

        var xlsxFin = await client.GetAsync("/api/exportacoes/financeiro.xlsx");
        xlsxFin.StatusCode.Should().Be(HttpStatusCode.OK);
        var bytesFin = await xlsxFin.Content.ReadAsByteArrayAsync();
        bytesFin.Length.Should().BeGreaterThan(200);
        bytesFin[0].Should().Be((byte)'P');

        var docx = await client.GetAsync("/api/exportacoes/processos/2101760-84.2025.8.26.0000/dossie.docx?tribunal=TJSP&classe=Agravo+de+Instrumento");
        docx.StatusCode.Should().Be(HttpStatusCode.OK);
        docx.Content.Headers.ContentType?.MediaType.Should().Be("application/vnd.openxmlformats-officedocument.wordprocessingml.document");
        var bytesDocx = await docx.Content.ReadAsByteArrayAsync();
        bytesDocx.Length.Should().BeGreaterThan(200);
        bytesDocx[0].Should().Be((byte)'P');
        bytesDocx[1].Should().Be((byte)'K');
    }
}
