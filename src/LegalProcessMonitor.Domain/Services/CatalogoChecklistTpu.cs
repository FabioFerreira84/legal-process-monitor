using System.Collections.Generic;
using LegalProcessMonitor.Domain.Entities;

namespace LegalProcessMonitor.Domain.Services;

/// <summary>
/// Catálogo objetivo de requisitos processuais e documentos obrigatórios por classe TPU/CNJ
/// baseado diretamente no CPC/2015, Lei 12.016/09, LEF e CLT.
/// </summary>
public static class CatalogoChecklistTpu
{
    private static readonly Dictionary<int, ChecklistClasseTpu> Checklists = new()
    {
        [202] = new(202, "Agravo de Instrumento",
        [
            new("AI-01", "Petição inicial, contestação e petição que ensejou a decisão agravada", "Art. 1.017, I, CPC", true),
            new("AI-02", "Decisão agravada e certidão da respectiva intimação", "Art. 1.017, I, CPC", true),
            new("AI-03", "Procurações outorgadas aos advogados do agravante e agravado", "Art. 1.017, I, CPC", true),
            new("AI-04", "Comprovante de pagamento de preparo / porte de retorno (ou pedido de gratuidade)", "Art. 1.017, §1º, CPC", true),
            new("AI-05", "Comunicação ao juízo de 1º grau em 3 dias (se autos físicos)", "Art. 1.018, §2º, CPC", false)
        ]),
        [7] = new(7, "Procedimento Comum Cível",
        [
            new("PC-01", "Qualificação completa das partes (CPF/CNPJ, e-mail, endereço)", "Art. 319, II, CPC", true),
            new("PC-02", "Fatos, fundamentos jurídicos e pedido determinado", "Art. 319, III-IV, CPC", true),
            new("PC-03", "Valor da causa", "Art. 319, V, CPC", true),
            new("PC-04", "Opção pela audiência de conciliação ou mediação", "Art. 319, VII, CPC", true),
            new("PC-05", "Documentos indispensáveis à propositura e custas iniciais", "Art. 320 e Art. 290, CPC", true)
        ]),
        [120] = new(120, "Mandado de Segurança Cível",
        [
            new("MS-01", "Prova pré-constituída integral (direito líquido e certo)", "Art. 1º, Lei 12.016/09", true),
            new("MS-02", "Indicação precisa da autoridade coatora e pessoa jurídica vinculada", "Art. 6º, Lei 12.016/09", true),
            new("MS-03", "Verificação do prazo decadencial de 120 dias da ciência", "Art. 23, Lei 12.016/09", true),
            new("MS-04", "Custas iniciais ou pedido de gratuidade", "Art. 98, CPC", true)
        ]),
        [159] = new(159, "Execução de Título Extrajudicial",
        [
            new("EX-01", "Título executivo extrajudicial líquido, certo e exigível", "Art. 784 e Art. 798, I, 'a', CPC", true),
            new("EX-02", "Demonstrativo discriminado e atualizado do débito", "Art. 798, I, 'b', CPC", true),
            new("EX-03", "Prova do implemento de condição/termo, se houver", "Art. 798, I, 'c'-'d', CPC", false),
            new("EX-04", "Indicação de bens à penhora (opcional)", "Art. 798, II, 'c', CPC", false)
        ]),
        [198] = new(198, "Apelação Cível",
        [
            new("AP-01", "Conferência de tempestividade (15 dias úteis; dobro Fazenda/MP/DP)", "Art. 1.003, §5º, CPC", true),
            new("AP-02", "Razões recursais com dialeticidade", "Art. 1.010, II-III, CPC", true),
            new("AP-03", "Guia e comprovante de preparo recursal", "Art. 1.007, CPC", true)
        ]),
        [985] = new(985, "Reclamação Trabalhista (Rito Ordinário)",
        [
            new("RT-01", "Pedido certo, determinado e com indicação do valor estimado", "Art. 840, §1º, CLT", true),
            new("RT-02", "CTPS, TRCT, holerites e extratos FGTS", "Art. 840, CLT", false),
            new("RT-03", "Procuração e declaração de hipossuficiência (se aplicável)", "Art. 790, §3º, CLT", false)
        ]),
        [1116] = new(1116, "Execução Fiscal",
        [
            new("EF-01", "Certidão de Dívida Ativa (CDA) com requisitos legais", "Art. 2º, §5º, Lei 6.830/80", true),
            new("EF-02", "Verificação de prescrição originária e intercorrente", "Art. 174 CTN / Art. 40 LEF", true)
        ])
    };

    public static ChecklistClasseTpu? ObterPorClasse(int codigoClasseTpu)
        => Checklists.TryGetValue(codigoClasseTpu, out var c) ? c : null;

    public static IReadOnlyList<ChecklistClasseTpu> ListarTodos()
        => new List<ChecklistClasseTpu>(Checklists.Values);
}
