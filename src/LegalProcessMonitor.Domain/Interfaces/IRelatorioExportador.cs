using System.Collections.Generic;
using LegalProcessMonitor.Domain.Entities;

namespace LegalProcessMonitor.Domain.Interfaces;

public interface IRelatorioExportador
{
    byte[] ExportarContatosExcel(IReadOnlyList<ContatoComercial> contatos, string tenantId);
    byte[] ExportarFinanceiroExcel(
        IReadOnlyList<LancamentoFinanceiro> lancamentos,
        IReadOnlyList<RentabilidadeProcesso> rentabilidade,
        string tenantId);
    byte[] ExportarDossieWord(DossiePdfRequest request);
}
