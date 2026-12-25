using System;
using System.Collections.Generic;
using System.Globalization;
using System.Net.Http;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using LegalProcessMonitor.Domain.Entities;
using LegalProcessMonitor.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace LegalProcessMonitor.Infrastructure.Connectors.Jurisprudencia;

/// <summary>
/// Conector oficial focado no Superior Tribunal de Justiça (STJ).
/// Normalização de metadados (classe, órgão julgador/turma, número e ementa) inspirada no schema aberto de jjesusfilho/stj,
/// consultando publicações oficiais do STJ via DJEN/Comunica PJe com cache TTL e zero dados fictícios.
/// </summary>
public sealed partial class StjJurisprudenciaConnector : IJurisprudenciaConnector
{
    public string CodigoFonte => "STJ";

    private const string Fonte = "STJ (Publicações Oficiais / CNJ)";
    private static readonly TimeSpan CacheTtl = TimeSpan.FromMinutes(30);
    private readonly HttpClient _httpClient;
    private readonly ILogger<StjJurisprudenciaConnector> _logger;
    private readonly IConectorCacheRepository? _cache;

    [GeneratedRegex("<[^>]+>")]
    private static partial Regex HtmlTagRegex();

    [GeneratedRegex(@"\s+")]
    private static partial Regex WhitespaceRegex();

    public StjJurisprudenciaConnector(
        HttpClient httpClient,
        ILogger<StjJurisprudenciaConnector> logger,
        IConectorCacheRepository? cache = null)
    {
        _httpClient = httpClient;
        _logger = logger;
        _cache = cache;
    }

    public async Task<ResultadoBuscaJurisprudencia> BuscarAsync(
        string termo,
        string? siglaTribunal = null,
        int limite = 10,
        CancellationToken ct = default)
    {
        var termoLimpo = termo.Trim();
        var limitClamped = Math.Clamp(limite, 1, 30);

        var cacheKey = $"stj:juris:{limitClamped}:{termoLimpo.ToLowerInvariant()}";
        if (_cache is not null)
        {
            var cached = await _cache.ObterAsync(cacheKey, ct);
            if (!string.IsNullOrWhiteSpace(cached))
            {
                var desserializado = JsonSerializer.Deserialize<ResultadoBuscaJurisprudencia>(cached);
                if (desserializado is not null)
                {
                    return desserializado;
                }
            }
        }

        var url = $"https://comunicaapi.pje.jus.br/api/v1/comunicacao?siglaTribunal=STJ&texto={Uri.EscapeDataString(termoLimpo)}&itensPorPagina={limitClamped}&pagina=1";

        try
        {
            using var resp = await _httpClient.GetAsync(url, ct);
            if (!resp.IsSuccessStatusCode)
            {
                _logger.LogWarning("Fonte STJ respondeu HTTP {StatusCode} para busca '{Termo}'.", (int)resp.StatusCode, termoLimpo);
                return new ResultadoBuscaJurisprudencia(
                    termoLimpo, "STJ", 0, Array.Empty<JulgadoOficial>(), Fonte,
                    $"A fonte oficial do STJ respondeu HTTP {(int)resp.StatusCode}. Nenhum dado fictício foi retornado.");
            }

            await using var stream = await resp.Content.ReadAsStreamAsync(ct);
            using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: ct);
            var root = doc.RootElement;

            var total = root.TryGetProperty("count", out var countProp) && countProp.TryGetInt32(out var c) ? c : 0;
            var itens = new List<JulgadoOficial>();

            if (root.TryGetProperty("items", out var itemsProp) && itemsProp.ValueKind == JsonValueKind.Array)
            {
                foreach (var el in itemsProp.EnumerateArray())
                {
                    var id = el.TryGetProperty("id", out var idP) ? idP.ToString() : Guid.NewGuid().ToString("N")[..10];
                    var proc = el.TryGetProperty("numeroprocessocommascara", out var pmP) && !string.IsNullOrWhiteSpace(pmP.GetString())
                        ? pmP.GetString()!
                        : (el.TryGetProperty("numero_processo", out var pnP) ? pnP.GetString() ?? "" : "");
                    var orgao = el.TryGetProperty("nomeOrgao", out var oP) ? NormalizarOrgaoStj(oP.GetString()) : "STJ";
                    var classe = el.TryGetProperty("nomeClasse", out var cP) && !string.IsNullOrWhiteSpace(cP.GetString())
                        ? cP.GetString()!
                        : "Acórdão / Decisão STJ";
                    var rawTexto = el.TryGetProperty("texto", out var txP) ? txP.GetString() ?? "" : "";
                    var textoLimpo = LimparTexto(rawTexto);
                    if (textoLimpo.Length > 480)
                        textoLimpo = textoLimpo[..480] + "...";

                    DateOnly? dataPub = null;
                    if (el.TryGetProperty("data_disponibilizacao", out var dP) || el.TryGetProperty("datadisponibilizacao", out dP))
                    {
                        var ds = dP.GetString();
                        if (!string.IsNullOrWhiteSpace(ds) && ds.Length >= 10 &&
                            DateOnly.TryParseExact(ds[..10], "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed))
                        {
                            dataPub = parsed;
                        }
                    }

                    var link = el.TryGetProperty("link", out var lP) ? lP.GetString() : null;

                    itens.Add(new JulgadoOficial(
                        Id: $"stj-{id}",
                        Tribunal: "STJ",
                        NumeroProcesso: proc,
                        OrgaoJulgador: orgao,
                        Classe: classe,
                        DataPublicacao: dataPub,
                        EmentaResumo: textoLimpo,
                        FonteOficial: Fonte,
                        UrlOficial: string.IsNullOrWhiteSpace(link) ? null : link));
                }
            }

            var resultado = new ResultadoBuscaJurisprudencia(termoLimpo, "STJ", total > 0 ? total : itens.Count, itens, Fonte);
            if (_cache is not null)
            {
                await _cache.SalvarAsync(cacheKey, JsonSerializer.Serialize(resultado), CacheTtl, ct);
            }
            return resultado;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
        {
            _logger.LogWarning(ex, "Falha ao consultar fonte oficial STJ ({Fonte}).", Fonte);
            return new ResultadoBuscaJurisprudencia(
                termoLimpo, "STJ", 0, Array.Empty<JulgadoOficial>(), Fonte,
                "Fonte oficial do STJ temporariamente indisponível. Nenhum dado fictício foi retornado.");
        }
    }

    private static string NormalizarOrgaoStj(string? orgao)
    {
        if (string.IsNullOrWhiteSpace(orgao)) return "STJ";
        var limpo = WhitespaceRegex().Replace(orgao.Trim(), " ");
        return limpo.Contains("STJ", StringComparison.OrdinalIgnoreCase) ? limpo : $"STJ — {limpo}";
    }

    private static string LimparTexto(string html)
    {
        if (string.IsNullOrWhiteSpace(html)) return string.Empty;
        var semTags = HtmlTagRegex().Replace(html, " ");
        return WhitespaceRegex().Replace(semTags, " ").Trim();
    }
}
