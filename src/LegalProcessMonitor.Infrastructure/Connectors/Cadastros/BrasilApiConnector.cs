using System;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using LegalProcessMonitor.Domain.Entities;
using LegalProcessMonitor.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace LegalProcessMonitor.Infrastructure.Connectors.Cadastros;

/// <summary>
/// Conector oficial para consulta de CNPJ e CEP via BrasilAPI com cache SQLite (TTL 7 dias).
/// Nunca inventa dados: retorna null em 404 ou indisponibilidade externa.
/// </summary>
public sealed class BrasilApiConnector : IBrasilApiConnector
{
    private static readonly TimeSpan CacheTtl = TimeSpan.FromDays(7);
    private readonly HttpClient _httpClient;
    private readonly ILogger<BrasilApiConnector> _logger;
    private readonly IConectorCacheRepository? _cache;

    public BrasilApiConnector(
        HttpClient httpClient,
        ILogger<BrasilApiConnector> logger,
        IConectorCacheRepository? cache = null)
    {
        _httpClient = httpClient;
        _logger = logger;
        _cache = cache;
    }

    public async Task<DadosCnpjOficial?> ConsultarCnpjAsync(string cnpj, CancellationToken ct = default)
    {
        var digitos = new string((cnpj ?? string.Empty).Where(char.IsDigit).ToArray());
        if (digitos.Length != 14) return null;

        var cacheKey = $"brasilapi:cnpj:{digitos}";
        if (_cache is not null)
        {
            var cached = await _cache.ObterAsync(cacheKey, ct);
            if (!string.IsNullOrWhiteSpace(cached))
            {
                return JsonSerializer.Deserialize<DadosCnpjOficial>(cached);
            }
        }

        try
        {
            using var resp = await _httpClient.GetAsync($"https://brasilapi.com.br/api/cnpj/v1/{digitos}", ct);
            if (resp.StatusCode == HttpStatusCode.NotFound || !resp.IsSuccessStatusCode)
            {
                _logger.LogWarning("BrasilAPI CNPJ {Cnpj} retornou HTTP {Status}.", digitos, (int)resp.StatusCode);
                return null;
            }

            await using var stream = await resp.Content.ReadAsStreamAsync(ct);
            using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: ct);
            var r = doc.RootElement;

            var dto = new DadosCnpjOficial(
                Cnpj: digitos,
                RazaoSocial: LerString(r, "razao_social") ?? string.Empty,
                NomeFantasia: LerString(r, "nome_fantasia"),
                SituacaoCadastral: LerString(r, "descricao_situacao_cadastral"),
                Logradouro: LerString(r, "logradouro"),
                Numero: LerString(r, "numero"),
                Bairro: LerString(r, "bairro"),
                Municipio: LerString(r, "municipio"),
                Uf: LerString(r, "uf"),
                Cep: LerString(r, "cep"),
                Email: LerString(r, "email"),
                Telefone: LerString(r, "ddd_telefone_1"));

            if (_cache is not null && !string.IsNullOrWhiteSpace(dto.RazaoSocial))
            {
                await _cache.SalvarAsync(cacheKey, JsonSerializer.Serialize(dto), CacheTtl, ct);
            }

            return dto;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
        {
            _logger.LogWarning(ex, "Falha ao consultar CNPJ {Cnpj} na BrasilAPI.", digitos);
            return null;
        }
    }

    public async Task<DadosCepOficial?> ConsultarCepAsync(string cep, CancellationToken ct = default)
    {
        var digitos = new string((cep ?? string.Empty).Where(char.IsDigit).ToArray());
        if (digitos.Length != 8) return null;

        var cacheKey = $"brasilapi:cep:{digitos}";
        if (_cache is not null)
        {
            var cached = await _cache.ObterAsync(cacheKey, ct);
            if (!string.IsNullOrWhiteSpace(cached))
            {
                return JsonSerializer.Deserialize<DadosCepOficial>(cached);
            }
        }

        try
        {
            using var resp = await _httpClient.GetAsync($"https://brasilapi.com.br/api/cep/v2/{digitos}", ct);
            if (resp.StatusCode == HttpStatusCode.NotFound || !resp.IsSuccessStatusCode)
            {
                _logger.LogWarning("BrasilAPI CEP {Cep} retornou HTTP {Status}.", digitos, (int)resp.StatusCode);
                return null;
            }

            await using var stream = await resp.Content.ReadAsStreamAsync(ct);
            using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: ct);
            var r = doc.RootElement;

            var dto = new DadosCepOficial(
                Cep: digitos,
                Logradouro: LerString(r, "street"),
                Bairro: LerString(r, "neighborhood"),
                Cidade: LerString(r, "city"),
                Uf: LerString(r, "state"));

            if (_cache is not null && !string.IsNullOrWhiteSpace(dto.Cidade))
            {
                await _cache.SalvarAsync(cacheKey, JsonSerializer.Serialize(dto), CacheTtl, ct);
            }

            return dto;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
        {
            _logger.LogWarning(ex, "Falha ao consultar CEP {Cep} na BrasilAPI.", digitos);
            return null;
        }
    }

    private static string? LerString(JsonElement obj, string prop)
        => obj.TryGetProperty(prop, out var el) && el.ValueKind == JsonValueKind.String
            ? el.GetString()
            : null;
}
