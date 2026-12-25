using System;
using System.Globalization;
using System.Text.RegularExpressions;

namespace LegalProcessMonitor.Domain.Services;

public sealed record ResultadoClassificacaoPublicacao(
    string TipoAto,
    string Urgencia, // Critica | Alta | Media | Informativa
    int? PrazoDiasExtraido,
    bool PrazoEmDiasUteis,
    DateOnly? DataTermoFatalSugerida,
    string AcaoSugerida,
    string BaseLegalIndicativa);

/// <summary>
/// Classificador determinístico (regras objetivas + regex) para interpretar publicações do DJEN/CNJ.
/// Nunca inventa prazo quando o texto não menciona dias explicitamente.
/// </summary>
public static partial class ClassificadorPublicacaoDjen
{
    [GeneratedRegex(@"(?:prazo\s+de|em\s+até|no\s+prazo\s+legal\s+de|em)\s+(\d{1,3})(?:\s*\([^)]+\))?\s*dias?\s*(úteis|uteis|corridos)?", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex PrazoDiasRegex();

    public static ResultadoClassificacaoPublicacao Classificar(
        string? textoPublicacao,
        DateOnly? dataDisponibilizacao = null,
        string siglaTribunal = "TJSP")
    {
        var texto = (textoPublicacao ?? string.Empty).Trim();
        var norm = texto.ToLowerInvariant();

        // 1. Extrai prazo em dias apenas quando explicitamente mencionado no texto
        int? dias = null;
        bool emDiasUteis = true;
        var m = PrazoDiasRegex().Match(texto);
        if (m.Success && int.TryParse(m.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed) && parsed is >= 1 and <= 180)
        {
            dias = parsed;
            var qualifier = m.Groups[2].Value.ToLowerInvariant();
            if (qualifier == "corridos") emDiasUteis = false;
        }

        // 2. Classificação objetiva do tipo de ato
        string tipoAto;
        string urgencia;
        string acao;
        string baseLegal;

        if (norm.Contains("sentença") || norm.Contains("sentenca") || norm.Contains("julgo procedente") || norm.Contains("julgo improcedente"))
        {
            tipoAto = "Sentença";
            urgencia = "Critica";
            acao = "Analisar cabimento de Embargos de Declaração (5d) ou Apelação (15d úteis).";
            baseLegal = "Arts. 1.009 e 1.022 CPC/2015";
            dias ??= 15;
        }
        else if (norm.Contains("acórdão") || norm.Contains("acordao") || norm.Contains("negaram provimento") || norm.Contains("deram provimento"))
        {
            tipoAto = "Acórdão";
            urgencia = "Critica";
            acao = "Avaliar Embargos de Declaração (5d úteis) ou Recurso Especial/Extraordinário (15d úteis).";
            baseLegal = "Arts. 1.022 e 1.029 CPC/2015";
            dias ??= 15;
        }
        else if (norm.Contains("tutela de urgência") || norm.Contains("tutela de urgencia") || norm.Contains("liminar") || norm.Contains("bloqueio") || norm.Contains("penhora"))
        {
            tipoAto = "Decisão / Tutela ou Constrição";
            urgencia = "Critica";
            acao = "Avaliar cumprimento imediato ou Agravo de Instrumento (15d úteis).";
            baseLegal = "Arts. 300 e 1.015 CPC/2015";
        }
        else if (norm.Contains("contestação") || norm.Contains("contestacao") || norm.Contains("apresentar defesa"))
        {
            tipoAto = "Intimação para Contestação / Defesa";
            urgencia = "Alta";
            acao = "Elaborar Contestação (Art. 335 CPC) com atenção a preliminares e risco de revelia.";
            baseLegal = "Arts. 335 e 344 CPC/2015";
            dias ??= 15;
        }
        else if (norm.Contains("réplica") || norm.Contains("replica") || norm.Contains("impugnação à contestação"))
        {
            tipoAto = "Réplica à Contestação";
            urgencia = "Alta";
            acao = "Apresentar Réplica refutando preliminares e documentos juntados pela defesa.";
            baseLegal = "Arts. 350 e 351 CPC/2015";
            dias ??= 15;
        }
        else if (norm.Contains("emenda") && norm.Contains("inicial"))
        {
            tipoAto = "Emenda à Petição Inicial";
            urgencia = "Alta";
            acao = "Cumprir determinação de emenda no prazo legal sob pena de indeferimento.";
            baseLegal = "Art. 321 CPC/2015";
            dias ??= 15;
        }
        else if (norm.Contains("pagamento") && (norm.Contains("523") || norm.Contains("cumprimento de sentença")))
        {
            tipoAto = "Intimação para Pagamento (Art. 523 CPC)";
            urgencia = "Critica";
            acao = "Efetuar pagamento ou preparar Impugnação sob pena de multa 10% + honorários 10%.";
            baseLegal = "Art. 523, § 1º, CPC/2015";
            dias ??= 15;
        }
        else if (norm.Contains("distribuição") || norm.Contains("distribuicao") || norm.Contains("distribuído"))
        {
            tipoAto = "Distribuição / Autuação";
            urgencia = "Informativa";
            acao = "Conferir relator sorteado, órgão julgador e registrar o polo do escritório.";
            baseLegal = "Art. 285 CPC/2015";
        }
        else if (norm.Contains("despacho") || norm.Contains("manifeste-se") || norm.Contains("intimação") || norm.Contains("intimacao"))
        {
            tipoAto = "Despacho / Intimação Geral";
            urgencia = dias.HasValue ? "Media" : "Informativa";
            acao = dias.HasValue
                ? $"Cumprir manifestação determinada no prazo identificado de {dias} dia(s)."
                : "Ler inteiro teor da certidão oficial para confirmar providência e eventual prazo.";
            baseLegal = "Art. 218 CPC/2015";
        }
        else
        {
            tipoAto = "Publicação Processual";
            urgencia = dias.HasValue ? "Media" : "Informativa";
            acao = "Conferir inteiro teor no DJEN oficial e definir próximo passo.";
            baseLegal = "Resolução CNJ nº 455/2022";
        }

        DateOnly? termoFatal = null;
        if (dias.HasValue && dataDisponibilizacao.HasValue && emDiasUteis)
        {
            var calc = CalculadoraPrazoForense.Calcular(
                dataMarco: dataDisponibilizacao.Value,
                diasPrazoBase: dias.Value,
                ehDisponibilizacaoDjen: true,
                prazoEmDobro: false,
                siglaTribunal: string.IsNullOrWhiteSpace(siglaTribunal) ? "TJSP" : siglaTribunal.Trim());
            termoFatal = calc.DataTermoFatal;
        }
        else if (dias.HasValue && dataDisponibilizacao.HasValue && !emDiasUteis)
        {
            termoFatal = dataDisponibilizacao.Value.AddDays(dias.Value);
        }

        return new ResultadoClassificacaoPublicacao(tipoAto, urgencia, dias, emDiasUteis, termoFatal, acao, baseLegal);
    }
}
