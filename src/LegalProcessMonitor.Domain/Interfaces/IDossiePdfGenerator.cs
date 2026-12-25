using System;
using LegalProcessMonitor.Domain.Services;

namespace LegalProcessMonitor.Domain.Interfaces;

public sealed record DossiePdfRequest(
    string NumeroProcesso,
    string ClasseProcessual,
    string OrgaoJulgador,
    string Tribunal,
    string? Responsavel,
    string? UltimoAndamento,
    CalculoPrazoForenseResult? CalculoPrazo,
    string? AuditoriaHashSha256 = null,
    string? ConferidoPor = null);

public interface IDossiePdfGenerator
{
    byte[] GerarDossiePdf(DossiePdfRequest request);
}
