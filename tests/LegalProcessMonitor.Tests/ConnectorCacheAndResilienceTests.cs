using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using FluentAssertions;
using LegalProcessMonitor.Infrastructure.Connectors.Jurisprudencia;
using LegalProcessMonitor.Infrastructure.Connectors.Resilience;
using LegalProcessMonitor.Infrastructure.Repositories;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace LegalProcessMonitor.Tests;

public class ConnectorCacheAndResilienceTests
{
    private sealed class SequenceHandler : HttpMessageHandler
    {
        private readonly Func<int, HttpResponseMessage> _factory;
        public int Calls { get; private set; }

        public SequenceHandler(Func<int, HttpResponseMessage> factory)
        {
            _factory = factory;
        }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Calls++;
            return Task.FromResult(_factory(Calls));
        }
    }

    [Fact]
    public async Task SqliteConectorCache_DeveRespeitarTtl()
    {
        var tempDb = Path.Combine(Path.GetTempPath(), $"cache_test_{Guid.NewGuid():N}.db");
        try
        {
            var cache = new SqliteConectorCacheRepository($"Data Source={tempDb};Pooling=False");
            await cache.SalvarAsync("k1", "{\"ok\":true}", TimeSpan.FromSeconds(10));
            (await cache.ObterAsync("k1")).Should().Be("{\"ok\":true}");

            await cache.SalvarAsync("k2", "{\"exp\":true}", TimeSpan.FromMilliseconds(50));
            await Task.Delay(120);
            (await cache.ObterAsync("k2")).Should().BeNull();
        }
        finally
        {
            if (File.Exists(tempDb)) File.Delete(tempDb);
        }
    }

    [Fact]
    public async Task ResilientOutboundHandler_DeveFazerRetryEm503E429()
    {
        var seq = new SequenceHandler(call => call switch
        {
            1 => new HttpResponseMessage(HttpStatusCode.ServiceUnavailable),
            2 => new HttpResponseMessage(HttpStatusCode.TooManyRequests),
            _ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("ok") }
        });

        var handler = new ResilientOutboundHandler(maxConcurrency: 2, maxRetries: 2, baseDelay: TimeSpan.FromMilliseconds(10))
        {
            InnerHandler = seq
        };

        using var client = new HttpClient(handler);
        using var resp = await client.GetAsync("https://example.test/ping");

        resp.StatusCode.Should().Be(HttpStatusCode.OK);
        seq.Calls.Should().Be(3);
    }

    [Fact]
    public async Task DjenJurisprudenciaConnector_DeveCachearSucessoENaoCachearErro()
    {
        var tempDb = Path.Combine(Path.GetTempPath(), $"djen_cache_{Guid.NewGuid():N}.db");
        try
        {
            var cache = new SqliteConectorCacheRepository($"Data Source={tempDb};Pooling=False");
            var jsonOk = """{"count":1,"items":[{"id":"10","siglaTribunal":"TJSP","numeroprocessocommascara":"0000001-73.2023.8.26.0100","nomeOrgao":"1ª Vara","nomeClasse":"Apelação","data_disponibilizacao":"2026-12-01","texto":"<p>Dano moral configurado.</p>"}]}""";

            var seq = new SequenceHandler(call => call == 1
                ? new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(jsonOk, Encoding.UTF8, "application/json") }
                : new HttpResponseMessage(HttpStatusCode.InternalServerError));

            var connector = new DjenJurisprudenciaConnector(new HttpClient(seq), NullLogger<DjenJurisprudenciaConnector>.Instance, cache);

            var r1 = await connector.BuscarAsync("dano moral", "TJSP", 5);
            var r2 = await connector.BuscarAsync("dano moral", "TJSP", 5);
            var rErro = await connector.BuscarAsync("inexistente", "TJSP", 5);

            r1.Itens.Should().HaveCount(1);
            r2.Itens.Should().HaveCount(1);
            rErro.Itens.Should().BeEmpty();
            rErro.Aviso.Should().NotBeNullOrWhiteSpace();
            seq.Calls.Should().Be(2); // 1 sucesso (2ª veio do cache) + 1 erro (não cacheado)
        }
        finally
        {
            if (File.Exists(tempDb)) File.Delete(tempDb);
        }
    }
}
