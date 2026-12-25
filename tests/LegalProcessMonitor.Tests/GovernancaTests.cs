using System;
using System.IO;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading.Tasks;
using FluentAssertions;
using LegalProcessMonitor.Domain.Entities;
using LegalProcessMonitor.Infrastructure.Repositories;
using Microsoft.AspNetCore.Mvc.Testing;
using Xunit;

namespace LegalProcessMonitor.Tests;

public class GovernancaTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;

    public GovernancaTests(WebApplicationFactory<Program> factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Atividades_AppendOnly_DeveRegistrarEListar()
    {
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-Tenant-Id", "tenant-gov-teste");

        var post = await client.PostAsJsonAsync(
            "/api/governanca/atividades",
            new RegistrarAtividadeRequest("Conferiu Prazo", "Processo", "0000001-73.2023.8.26.0100", "Prazo D+15"));
        post.StatusCode.Should().Be(HttpStatusCode.Created);

        var list = await client.GetFromJsonAsync<EventoAtividadeWorkspace[]>("/api/governanca/atividades?limite=10");
        list.Should().Contain(e => e.Acao == "Conferiu Prazo" && e.EntidadeTipo == "Processo");
    }

    [Fact]
    public async Task BackupSqlite_ComoAdminAutenticado_DeveGerarArquivoEChecksumSha256()
    {
        var client = _factory.CreateClient();
        var email = $"admin-{Guid.NewGuid():N}@lexferreira.test";
        var reg = await client.PostAsJsonAsync("/api/auth/register", new
        {
            email,
            nome = "Admin Teste",
            senha = "Password123!",
            tenantId = "tenant-gov-teste",
            role = "Admin"
        });
        reg.StatusCode.Should().Be(HttpStatusCode.OK);
        using var doc = JsonDocument.Parse(await reg.Content.ReadAsStringAsync());
        var token = doc.RootElement.GetProperty("token").GetString();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var resp = await client.PostAsync("/api/governanca/backup-sqlite", null);
        resp.StatusCode.Should().Be(HttpStatusCode.OK);

        var res = await resp.Content.ReadFromJsonAsync<ResultadoBackupSqlite>();
        res.Should().NotBeNull();
        res!.TamanhoBytes.Should().BeGreaterThan(0);
        res.Sha256.Should().HaveLength(64);
    }

    [Fact]
    public async Task SqliteAtividadeRepo_NaoDevePermitirUpdateNemDelete()
    {
        var tempDb = Path.Combine(Path.GetTempPath(), $"gov_test_{Guid.NewGuid():N}.db");
        try
        {
            var repo = new SqliteAtividadeWorkspaceRepository($"Data Source={tempDb};Pooling=False");
            var ev = await repo.RegistrarAsync(new EventoAtividadeWorkspace("e1", "t1", "user", "Login", "Auth", null, null, DateTime.UtcNow));
            ev.Id.Should().Be("e1");

            using var conn = new Microsoft.Data.Sqlite.SqliteConnection($"Data Source={tempDb};Pooling=False");
            conn.Open();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "DELETE FROM workspace_atividades WHERE id = 'e1';";
            var act = () => cmd.ExecuteNonQuery();
            act.Should().Throw<Microsoft.Data.Sqlite.SqliteException>().WithMessage("*append-only*");
        }
        finally
        {
            if (File.Exists(tempDb)) File.Delete(tempDb);
        }
    }
}
