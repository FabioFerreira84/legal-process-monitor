using System;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;

namespace LegalProcessMonitor.Infrastructure.Connectors.Resilience;

/// <summary>
/// Handler HTTP de saída com controle de concorrência (rate limit) e retry exponencial com jitter.
/// Inspirado nas boas práticas de resiliência do toolkit lucmolero/nanojud.
/// </summary>
public sealed class ResilientOutboundHandler : DelegatingHandler
{
    private readonly SemaphoreSlim _gate;
    private readonly int _maxRetries;
    private readonly TimeSpan _baseDelay;
    private readonly ILogger<ResilientOutboundHandler>? _logger;

    public ResilientOutboundHandler(
        int maxConcurrency = 4,
        int maxRetries = 2,
        TimeSpan? baseDelay = null,
        ILogger<ResilientOutboundHandler>? logger = null)
    {
        _gate = new SemaphoreSlim(Math.Max(1, maxConcurrency), Math.Max(1, maxConcurrency));
        _maxRetries = Math.Clamp(maxRetries, 0, 5);
        _baseDelay = baseDelay ?? TimeSpan.FromMilliseconds(250);
        _logger = logger;
    }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            for (var tentativa = 0; ; tentativa++)
            {
                try
                {
                    var response = await base.SendAsync(request, cancellationToken);
                    if (!EhTransitorio(response.StatusCode) || tentativa >= _maxRetries)
                    {
                        return response;
                    }

                    var delay = CalcularDelay(tentativa, response.Headers.RetryAfter?.Delta);
                    _logger?.LogWarning(
                        "Resposta transitória HTTP {StatusCode} em {Method} {Uri}. Retry {Attempt}/{Max} em {DelayMs}ms.",
                        (int)response.StatusCode, request.Method, request.RequestUri, tentativa + 1, _maxRetries, (int)delay.TotalMilliseconds);

                    response.Dispose();
                    await Task.Delay(delay, cancellationToken);
                }
                catch (HttpRequestException ex) when (tentativa < _maxRetries && !cancellationToken.IsCancellationRequested)
                {
                    var delay = CalcularDelay(tentativa, null);
                    _logger?.LogWarning(
                        ex,
                        "Erro de rede em {Method} {Uri}. Retry {Attempt}/{Max} em {DelayMs}ms.",
                        request.Method, request.RequestUri, tentativa + 1, _maxRetries, (int)delay.TotalMilliseconds);

                    await Task.Delay(delay, cancellationToken);
                }
            }
        }
        finally
        {
            _gate.Release();
        }
    }

    private TimeSpan CalcularDelay(int tentativa, TimeSpan? retryAfter)
    {
        if (retryAfter.HasValue && retryAfter.Value > TimeSpan.Zero && retryAfter.Value <= TimeSpan.FromSeconds(10))
        {
            return retryAfter.Value;
        }

        var exp = _baseDelay.TotalMilliseconds * Math.Pow(2, tentativa);
        var jitter = Random.Shared.Next(0, (int)Math.Max(10, _baseDelay.TotalMilliseconds / 2));
        return TimeSpan.FromMilliseconds(Math.Min(exp + jitter, 5000));
    }

    private static bool EhTransitorio(HttpStatusCode status) =>
        status is HttpStatusCode.TooManyRequests
            or HttpStatusCode.BadGateway
            or HttpStatusCode.ServiceUnavailable
            or HttpStatusCode.GatewayTimeout;
}
