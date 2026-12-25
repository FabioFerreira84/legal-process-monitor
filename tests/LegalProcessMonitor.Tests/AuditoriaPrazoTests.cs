using System;
using System.IO;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading.Tasks;
using FluentAssertions;
using LegalProcessMonitor.Domain.Entities;
using LegalProcessMonitor.Domain.Services;
using LegalProcessMonitor.Infrastructure.Repositories;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;

namespace LegalProcessMonitor.Tests;

public class AuditoriaPrazoTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly HttpClient _client;

    public AuditoriaPrazoTests(WebApplicationFactory<Program> factory)
    {
        _client = factory.CreateClient();
    }

    [Fact]
    public void Hasher_DeveSerDeterministicoESensivelAQualquerAlteracao()
    {
        var baseReg = new RegistroAuditoriaPrazo(
            Id: "aud-1",
            TenantId: "escritorio-a",
            NumeroProcesso: "2101760-84.2025.8.26.0000",
            ConferidoPor: "adv@escritorio.example",
            TimestampUtc: new DateTime(2026, 12, 25, 12, 0, 0, DateTimeKind.Utc),
            DataDisponibilizacao: new DateOnly(2026, 10, 23),
            DataPublicacao: new DateOnly(2026, 10, 26),
            DataInicioPrazo: new DateOnly(2026, 10, 27),
            DataTermoFatal: new DateOnly(2026, 11, 17),
            DiasPrazoBase: 15,
            PrazoEmDobro: false,
            DiasUteisTotal: 15,
            SiglaTribunal: "TJSP",
            BaseLegal: "CPC/2015",
            FeriadosAplicados: Array.Empty<FeriadoOuSuspensao>(),
            HashSha256: string.Empty);

        var h1 = AuditoriaPrazoHasher.CalcularHash(baseReg);
        var h2 = AuditoriaPrazoHasher.CalcularHash(baseReg);
        var hAlterado = AuditoriaPrazoHasher.CalcularHash(baseReg with { DiasPrazoBase = 16 });
        var hOutroAutor = AuditoriaPrazoHasher.CalcularHash(baseReg with { ConferidoPor = "outro@escritorio.example" });

        h1.Should().Be(h2);
        h1.Should().HaveLength(64);
        hAlterado.Should().NotBe(h1);
        hOutroAutor.Should().NotBe(h1);
    }

    [Fact]
    public async Task SqliteAuditoria_TriggersDevemBloquearUpdateEDelete()
    {
        var dbPath = Path.Combine(Path.GetTempPath(), $"aud_test_{Guid.NewGuid():N}.db");
        try
        {
            var connStr = $"Data Source={dbPath}";
            var repo = new SqliteAuditoriaPrazoRepository(connStr);

            var salvo = await repo.RegistrarAsync(new RegistroAuditoriaPrazo(
                Id: string.Empty,
                TenantId: "tenant-teste",
                NumeroProcesso: "0001234-55.2026.8.26.0100",
                ConferidoPor: "qa@teste.example",
                TimestampUtc: DateTime.UtcNow,
                DataDisponibilizacao: new DateOnly(2026, 10, 23),
                DataPublicacao: new DateOnly(2026, 10, 26),
                DataInicioPrazo: new DateOnly(2026, 10, 27),
                DataTermoFatal: new DateOnly(2026, 11, 17),
                DiasPrazoBase: 15,
                PrazoEmDobro: false,
                DiasUteisTotal: 15,
                SiglaTribunal: "TJSP",
                BaseLegal: "CPC/2015",
                FeriadosAplicados: Array.Empty<FeriadoOuSuspensao>(),
                HashSha256: string.Empty));

            salvo.HashSha256.Should().HaveLength(64);

            await using var conn = new SqliteConnection(connStr);
            await conn.OpenAsync();

            await using var updateCmd = conn.CreateCommand();
            updateCmd.CommandText = "UPDATE auditoria_prazos SET dias_prazo_base = 99 WHERE id = @id;";
            updateCmd.Parameters.AddWithValue("@id", salvo.Id);
            Func<Task> actUpdate = async () => await updateCmd.ExecuteNonQueryAsync();
            await actUpdate.Should().ThrowAsync<SqliteException>();

            await using var deleteCmd = conn.CreateCommand();
            deleteCmd.CommandText = "DELETE FROM auditoria_prazos WHERE id = @id;";
            deleteCmd.Parameters.AddWithValue("@id", salvo.Id);
            Func<Task> actDelete = async () => await deleteCmd.ExecuteNonQueryAsync();
            await actDelete.Should().ThrowAsync<SqliteException>();
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            if (File.Exists(dbPath)) File.Delete(dbPath);
        }
    }

    [Fact]
    public async Task Api_ComJwt_DeveUsarAutorDoTokenEIgnorarConferidoPorForjado()
    {
        var unique = Guid.NewGuid().ToString("N")[..8];
        var email = $"auditor-{unique}@lexferreira.example";
        var tenant = $"aud-{unique}";
        var cnj = $"2101760-{unique}.2025.8.26.0000";

        var reg = await _client.PostAsJsonAsync("/api/auth/register", new
        {
            email,
            nome = "Auditor Real",
            senha = "Password#2026",
            tenantId = tenant,
            role = "Advogado"
        });
        var token = (await reg.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("token").GetString()!;

        using var req = new HttpRequestMessage(HttpMethod.Post, "/api/auditoria-prazos")
        {
            Content = JsonContent.Create(new
            {
                numeroProcesso = cnj,
                dataMarcoIso = "2026-10-23",
                diasUteis = 15,
                tribunal = "TJSP",
                conferidoPor = "usuario-forjado@invasor.example"
            })
        };
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var resp = await _client.SendAsync(req);
        resp.StatusCode.Should().Be(HttpStatusCode.OK);
        var json = await resp.Content.ReadFromJsonAsync<JsonElement>();
        json.GetProperty("conferidoPor").GetString().Should().Be(email);
        json.GetProperty("hashSha256").GetString().Should().HaveLength(64);
    }
}
