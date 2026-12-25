using System.Net;
using System.Net.Http.Json;
using System.Threading.Tasks;
using FluentAssertions;
using LegalProcessMonitor.Domain.Entities;
using Microsoft.AspNetCore.Mvc.Testing;
using Xunit;

namespace LegalProcessMonitor.Tests;

public class PreferenciasUsuarioTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;

    public PreferenciasUsuarioTests(WebApplicationFactory<Program> factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Preferencias_DeveSalvarERecuperarEValidarTelaInicial()
    {
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-Tenant-Id", "tenant-prefs-teste");

        var req = new AtualizarPreferenciasRequest(
            TelaInicial: "prazos",
            OrdemMenuSidebar: ["prazos", "inbox", "dossie"],
            ItensMenuOcultos: ["contatos", "dossie"]); // dossie não pode ser ocultado

        var putResp = await client.PutAsJsonAsync("/api/preferencias", req);
        putResp.StatusCode.Should().Be(HttpStatusCode.OK);
        var salvo = await putResp.Content.ReadFromJsonAsync<PreferenciasUsuario>();
        salvo.Should().NotBeNull();
        salvo!.TelaInicial.Should().Be("prazos");
        salvo.OrdemMenuSidebar[0].Should().Be("prazos");
        salvo.OrdemMenuSidebar.Should().HaveCount(6);
        salvo.ItensMenuOcultos.Should().Contain("contatos").And.NotContain("dossie");

        var getResp = await client.GetAsync("/api/preferencias");
        getResp.StatusCode.Should().Be(HttpStatusCode.OK);
        var lido = await getResp.Content.ReadFromJsonAsync<PreferenciasUsuario>();
        lido!.TelaInicial.Should().Be("prazos");
        lido.OrdemMenuSidebar[0].Should().Be("prazos");

        var badResp = await client.PutAsJsonAsync("/api/preferencias", new AtualizarPreferenciasRequest("inexistente", null, null));
        badResp.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }
}
