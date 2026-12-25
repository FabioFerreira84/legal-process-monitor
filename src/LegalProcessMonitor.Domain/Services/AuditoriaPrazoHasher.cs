using System;
using System.Globalization;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using LegalProcessMonitor.Domain.Entities;

namespace LegalProcessMonitor.Domain.Services;

/// <summary>
/// Gera hash SHA-256 canônico e determinístico para um snapshot de auditoria de prazo.
/// Qualquer alteração em datas, dias, tribunal, feriados ou conferente altera o selo.
/// </summary>
public static class AuditoriaPrazoHasher
{
    public static string CalcularHash(RegistroAuditoriaPrazo registro)
    {
        ArgumentNullException.ThrowIfNull(registro);

        var feriadosCanonicos = string.Join(";",
            registro.FeriadosAplicados
                .OrderBy(f => f.Data)
                .ThenBy(f => f.Descricao, StringComparer.Ordinal)
                .Select(f => $"{f.Data.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}:{f.Descricao.Trim()}"));

        var payload = string.Join("|",
            registro.TenantId,
            registro.NumeroProcesso,
            registro.ConferidoPor,
            registro.TimestampUtc.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture),
            registro.DataDisponibilizacao.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            registro.DataPublicacao.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            registro.DataInicioPrazo.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            registro.DataTermoFatal.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            registro.DiasPrazoBase.ToString(CultureInfo.InvariantCulture),
            registro.PrazoEmDobro ? "1" : "0",
            registro.DiasUteisTotal.ToString(CultureInfo.InvariantCulture),
            registro.SiglaTribunal,
            registro.BaseLegal,
            feriadosCanonicos);

        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(payload));
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }
}
