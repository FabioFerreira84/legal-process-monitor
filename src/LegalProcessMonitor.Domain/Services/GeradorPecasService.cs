using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using LegalProcessMonitor.Domain.Entities;

namespace LegalProcessMonitor.Domain.Services;

/// <summary>
/// Motor determinístico de geração de peças jurídicas estruturadas (mail-merge)
/// usando exclusivamente dados persistidos de Cliente, Processo e Escritório.
/// Zero texto inventado por IA / zero jurisprudência fictícia.
/// </summary>
public static class GeradorPecasService
{
    private static readonly IReadOnlyList<ModeloPecaJuridica> Modelos =
    [
        // === COMUNS A AMBOS OS POLOS ===
        new("procuracao", "Procuração Ad Judicia et Extra", "Art. 105 do CPC/2015",
            "Outorga de poderes gerais e especiais para atuação judicial e extrajudicial.", null,
            """
            PROCURAÇÃO AD JUDICIA ET EXTRA

            OUTORGANTE: {{CLIENTE_NOME}}, inscrito(a) no CPF/CNPJ sob o nº {{CLIENTE_DOC}}, residente/sediado(a) em {{CLIENTE_ENDERECO}}, e-mail {{CLIENTE_EMAIL}}, telefone {{CLIENTE_TELEFONE}}.

            OUTORGADO(A): {{ESCRITORIO_NOME}}, com inscrição na OAB sob o nº {{ADVOGADO_OAB}}.

            PODERES: Pelo presente instrumento particular de mandato, o(a) Outorgante nomeia e constitui o(a) Outorgado(a) como seu(sua) bastante procurador(a), conferindo-lhe os poderes da cláusula "ad judicia et extra", para representá-lo(a) perante qualquer Juízo, Tribunal ou órgão público, especialmente nos autos nº {{PROCESSO_CNJ}} ({{ORGAO_JULGADOR}} / {{TRIBUNAL}}), podendo praticar todos os atos necessários ao fiel desempenho do mandato, inclusive receber citação, confessar, reconhecer a procedência do pedido, transigir, desistir, renunciar ao direito sobre o qual se funda a ação, receber, dar quitação e firmar compromisso, nos termos do art. 105 do CPC/2015.

            Local e data: {{DATA_HOJE}}.

            _____________________________________________
            {{CLIENTE_NOME}}
            CPF/CNPJ: {{CLIENTE_DOC}}
            """),

        new("hipossuficiencia", "Declaração de Hipossuficiência (Justiça Gratuita)", "Arts. 98 e 99 do CPC/2015",
            "Declaração objetiva para requerimento de gratuidade de justiça.", null,
            """
            DECLARAÇÃO DE HIPOSSUFICIÊNCIA ECONÔMICA

            Eu, {{CLIENTE_NOME}}, inscrito(a) no CPF/CNPJ sob o nº {{CLIENTE_DOC}}, residente/domiciliado(a) em {{CLIENTE_ENDERECO}}, DECLARO, sob as penas da lei e para os fins dos arts. 98 e 99, § 3º, do CPC/2015, que não possuo condições financeiras de arcar com as custas, despesas processuais e honorários advocatícios sem prejuízo do sustento próprio e de minha família.

            Processo de referência: {{PROCESSO_CNJ}} — {{ORGAO_JULGADOR}} ({{TRIBUNAL}}).

            Local e data: {{DATA_HOJE}}.

            _____________________________________________
            {{CLIENTE_NOME}}
            CPF/CNPJ: {{CLIENTE_DOC}}
            """),

        new("juntada", "Petição de Juntada de Documentos / Procuração", "Art. 435 do CPC/2015",
            "Peça simples para protocolo rápido de documentos ou instrumento de mandato.", null,
            """
            EXCELENTÍSSIMO(A) SENHOR(A) DOUTOR(A) JUIZ(A) DE DIREITO — {{ORGAO_JULGADOR}} ({{TRIBUNAL}})

            Processo nº {{PROCESSO_CNJ}}
            Classe: {{CLASSE}}

            {{CLIENTE_NOME}}, já qualificado(a) nos autos em epígrafe, por seu(sua) advogado(a) subscritor(a) ({{ESCRITORIO_NOME}} — OAB {{ADVOGADO_OAB}}), vem, respeitosamente, requerer a JUNTADA aos autos dos documentos anexos, para todos os fins de direito, nos termos do art. 435 do CPC/2015.

            {{COMPLEMENTO_FATOS}}

            Termos em que pede e espera deferimento.

            {{DATA_HOJE}}.

            _____________________________________________
            {{ESCRITORIO_NOME}}
            OAB {{ADVOGADO_OAB}}
            """),

        new("embargos-declaracao", "Embargos de Declaração", "Arts. 1.022 e 1.025 do CPC/2015",
            "Esqueleto objetivo para sanar omissão, contradição, obscuridade ou prequestionar.", null,
            """
            EXCELENTÍSSIMO(A) SENHOR(A) DOUTOR(A) JUIZ(A) / DESEMBARGADOR(A) RELATOR(A)
            {{ORGAO_JULGADOR}} — {{TRIBUNAL}}

            Processo nº {{PROCESSO_CNJ}}
            Classe: {{CLASSE}}

            {{CLIENTE_NOME}}, por seu(sua) advogado(a) ({{ESCRITORIO_NOME}} — OAB {{ADVOGADO_OAB}}), vem, tempestivamente (art. 1.023 do CPC), opor EMBARGOS DE DECLARAÇÃO, com fulcro no art. 1.022 do CPC/2015.

            1. DA TEMPESTIVIDADE
            [REVISAR: inserir data de disponibilização/publicação no DJEN e contagem em 5 dias úteis.]

            2. DO VÍCIO APONTADO (OMISSÃO / CONTRADIÇÃO / OBSCURIDADE / ERRO MATERIAL)
            {{COMPLEMENTO_FATOS}}

            3. DO PREQUESTIONAMENTO (ART. 1.025 DO CPC)
            Requer-se o enfrentamento expresso dos dispositivos legais invocados para fins de prequestionamento.

            4. DO PEDIDO
            Requer o conhecimento e acolhimento dos presentes embargos para sanar o vício apontado.

            {{DATA_HOJE}}.

            _____________________________________________
            {{ESCRITORIO_NOME}} — OAB {{ADVOGADO_OAB}}
            """),

        // === POLO ATIVO (AUTOR) ===
        new("inicial-civel", "Petição Inicial — Procedimento Comum Cível", "Art. 319 do CPC/2015",
            "Esqueleto completo com qualificação automática do Autor e requisitos do art. 319.", PoloEscritorio.Autor,
            """
            EXCELENTÍSSIMO(A) SENHOR(A) DOUTOR(A) JUIZ(A) DE DIREITO — {{ORGAO_JULGADOR}} ({{TRIBUNAL}})

            {{CLIENTE_NOME}}, inscrito(a) no CPF/CNPJ sob o nº {{CLIENTE_DOC}}, residente/sediado(a) em {{CLIENTE_ENDERECO}}, e-mail {{CLIENTE_EMAIL}}, telefone {{CLIENTE_TELEFONE}}, por intermédio de {{ESCRITORIO_NOME}} (OAB {{ADVOGADO_OAB}}), vem propor a presente AÇÃO DE PROCEDIMENTO COMUM em face de [NOME E QUALIFICAÇÃO DO RÉU], pelos fatos e fundamentos a seguir:

            1. DOS FATOS
            {{COMPLEMENTO_FATOS}}

            2. DO DIREITO E FUNDAMENTAÇÃO LEGAL
            [REVISAR: inserir dispositivos aplicáveis, contratos e provas documentais anexas.]

            3. DA AUDIÊNCIA DE CONCILIAÇÃO (ART. 319, VII, CPC)
            [REVISAR: informar se o Autor tem ou não interesse na audiência de conciliação/mediação.]

            4. DOS PEDIDOS
            a) A citação da parte Ré;
            b) A procedência dos pedidos formulados;
            c) A condenação em custas e honorários advocatícios (art. 85 do CPC).

            Valor da causa: [PREENCHER VALOR DA CAUSA].

            {{DATA_HOJE}}.

            _____________________________________________
            {{ESCRITORIO_NOME}} — OAB {{ADVOGADO_OAB}}
            """),

        new("replica", "Réplica à Contestação", "Arts. 350 e 351 do CPC/2015",
            "Esqueleto para impugnar preliminares e fatos impeditivos/modificativos/extintivos.", PoloEscritorio.Autor,
            """
            EXCELENTÍSSIMO(A) SENHOR(A) DOUTOR(A) JUIZ(A) DE DIREITO — {{ORGAO_JULGADOR}} ({{TRIBUNAL}})

            Processo nº {{PROCESSO_CNJ}}
            Classe: {{CLASSE}}

            {{CLIENTE_NOME}}, parte Autora, por seu(sua) advogado(a) ({{ESCRITORIO_NOME}} — OAB {{ADVOGADO_OAB}}), apresenta tempestivamente RÉPLICA À CONTESTAÇÃO, nos termos dos arts. 350 e 351 do CPC/2015.

            1. DA REFUTAÇÃO DAS PRELIMINARES
            [REVISAR: rebater individualmente eventuais preliminares do art. 337 do CPC.]

            2. DO MÉRITO E DOS DOCUMENTOS JUNTADOS PELA RÉ
            {{COMPLEMENTO_FATOS}}

            3. DO PEDIDO
            Requer o afastamento das preliminares e a total procedência da ação.

            {{DATA_HOJE}}.

            _____________________________________________
            {{ESCRITORIO_NOME}} — OAB {{ADVOGADO_OAB}}
            """),

        new("cumprimento-sentenca", "Pedido de Cumprimento de Sentença", "Art. 523 do CPC/2015",
            "Requerimento de intimação para pagamento em 15 dias úteis sob pena de multa 10% + hon. 10%.", PoloEscritorio.Autor,
            """
            EXCELENTÍSSIMO(A) SENHOR(A) DOUTOR(A) JUIZ(A) DE DIREITO — {{ORGAO_JULGADOR}} ({{TRIBUNAL}})

            Processo nº {{PROCESSO_CNJ}}

            {{CLIENTE_NOME}}, parte Exequente, por {{ESCRITORIO_NOME}} (OAB {{ADVOGADO_OAB}}), requer o início do CUMPRIMENTO DEFINITIVO DE SENTENÇA com fundamento no art. 523 do CPC/2015.

            1. DO DÉBITO ATUALIZADO
            {{COMPLEMENTO_FATOS}}
            [REVISAR: anexar demonstrativo discriminado e atualizado nos termos do art. 524 do CPC.]

            2. DO PEDIDO
            Requer a intimação da parte Executada para pagamento voluntário em 15 (quinze) dias úteis, sob pena de acréscimo automático de multa de 10% e honorários advocatícios de 10% (art. 523, § 1º, CPC).

            {{DATA_HOJE}}.

            _____________________________________________
            {{ESCRITORIO_NOME}} — OAB {{ADVOGADO_OAB}}
            """),

        // === POLO PASSIVO (RÉU) ===
        new("contestacao", "Contestação Cível", "Arts. 335, 336 e 337 do CPC/2015",
            "Esqueleto de defesa com preliminares do art. 337, impugnação específica e pedidos.", PoloEscritorio.Reu,
            """
            EXCELENTÍSSIMO(A) SENHOR(A) DOUTOR(A) JUIZ(A) DE DIREITO — {{ORGAO_JULGADOR}} ({{TRIBUNAL}})

            Processo nº {{PROCESSO_CNJ}}
            Classe: {{CLASSE}}

            {{CLIENTE_NOME}}, parte Ré, inscrito(a) no CPF/CNPJ sob o nº {{CLIENTE_DOC}}, sediado(a)/residente em {{CLIENTE_ENDERECO}}, por intermédio de {{ESCRITORIO_NOME}} (OAB {{ADVOGADO_OAB}}), vem apresentar tempestivamente CONTESTAÇÃO, com fundamento nos arts. 335 e seguintes do CPC/2015.

            1. DAS PRELIMINARES (ART. 337 DO CPC)
            [REVISAR: verificar incompetência, ilegitimidade, inépcia, falta de interesse, coisa julgada, prescrição/decadência.]

            2. DA IMPUGNAÇÃO ESPECÍFICA DOS FATOS E DO MÉRITO (ART. 341 CPC)
            {{COMPLEMENTO_FATOS}}

            3. DOS PEDIDOS
            a) O acolhimento das preliminares arguidas;
            b) No mérito, a total improcedência dos pedidos autorais;
            c) A condenação da parte Autora em custas e honorários (art. 85 do CPC).

            {{DATA_HOJE}}.

            _____________________________________________
            {{ESCRITORIO_NOME}} — OAB {{ADVOGADO_OAB}}
            """),

        new("impugnacao-cumprimento", "Impugnação ao Cumprimento de Sentença", "Art. 525 do CPC/2015",
            "Defesa técnica contra excesso de execução, nulidade de citação ou inexigibilidade.", PoloEscritorio.Reu,
            """
            EXCELENTÍSSIMO(A) SENHOR(A) DOUTOR(A) JUIZ(A) DE DIREITO — {{ORGAO_JULGADOR}} ({{TRIBUNAL}})

            Processo nº {{PROCESSO_CNJ}}

            {{CLIENTE_NOME}}, parte Executada, por {{ESCRITORIO_NOME}} (OAB {{ADVOGADO_OAB}}), apresenta tempestivamente IMPUGNAÇÃO AO CUMPRIMENTO DE SENTENÇA, com base no art. 525 do CPC/2015.

            1. DAS MATÉRIAS DE DEFESA (ART. 525, § 1º, CPC)
            {{COMPLEMENTO_FATOS}}
            [REVISAR: se alegar excesso de execução, declarar de imediato o valor que entende correto (art. 525, § 4º).]

            2. DO PEDIDO
            Requer o acolhimento da impugnação e a extinção ou adequação da execução.

            {{DATA_HOJE}}.

            _____________________________________________
            {{ESCRITORIO_NOME}} — OAB {{ADVOGADO_OAB}}
            """),

        new("contrarrazoes", "Contrarrazões Recursais", "Art. 1.010, § 1º / Art. 1.019, II, CPC",
            "Esqueleto de resposta a Apelação ou Agravo de Instrumento.", PoloEscritorio.Reu,
            """
            EGRÉGIO {{TRIBUNAL}} — {{ORGAO_JULGADOR}}

            Processo nº {{PROCESSO_CNJ}}
            Classe: {{CLASSE}}

            {{CLIENTE_NOME}}, parte Recorrida/Agravada, por {{ESCRITORIO_NOME}} (OAB {{ADVOGADO_OAB}}), apresenta tempestivamente CONTRARRAZÕES ao recurso interposto pela parte adversa.

            1. DA ADMISSIBILIDADE RECURSAL (PRELIMINAR)
            [REVISAR: verificar tempestividade, preparo, dialeticidade (art. 932, III, CPC) e prequestionamento.]

            2. DAS RAZÕES PARA MANUTENÇÃO DA DECISÃO RECORRIDA
            {{COMPLEMENTO_FATOS}}

            3. DO PEDIDO
            Requer o não conhecimento ou desprovimento do recurso, com majoração dos honorários recursais (art. 85, § 11, CPC).

            {{DATA_HOJE}}.

            _____________________________________________
            {{ESCRITORIO_NOME}} — OAB {{ADVOGADO_OAB}}
            """)
    ];

    public static IReadOnlyList<ModeloPecaJuridica> ListarModelos(PoloEscritorio polo)
        => polo == PoloEscritorio.Indefinido
            ? Modelos
            : Modelos.Where(m => m.PoloRestrito is null || m.PoloRestrito == polo).ToList();

    public static DiagnosticoPoloProcesso ObterDiagnosticoPorPolo(PoloEscritorio polo) => polo switch
    {
        PoloEscritorio.Autor => new(
            PoloEscritorio.Autor,
            "Diagnóstico — Polo Ativo (Autor / Exequente)",
            "Impulso processual, completude probatória e efetividade da cobrança.",
            [
                "Conferir requisitos da inicial (Art. 319 CPC) e documentos indispensáveis (Art. 320).",
                "Monitorar prescrição da pretensão e prazos de réplica/manifestação.",
                "Em fase de cumprimento, anexar memória discriminada atualizada (Art. 524 CPC)."
            ],
            ["inicial-civel", "replica", "cumprimento-sentenca", "juntada"]),

        PoloEscritorio.Reu => new(
            PoloEscritorio.Reu,
            "Diagnóstico — Polo Passivo (Réu / Executado)",
            "Proteção contra revelia, arguição de preliminares e redução de exposição financeira.",
            [
                "Atenção ao prazo fatal de defesa (15 dias úteis — Art. 335 CPC) sob pena de revelia (Art. 344).",
                "Avaliar preliminares do Art. 337 CPC (ilegitimidade, prescrição, inépcia, incompetência).",
                "Em cumprimento de sentença, monitorar risco de multa 10% + honorários 10% (Art. 523 §1º CPC)."
            ],
            ["contestacao", "impugnacao-cumprimento", "contrarrazoes", "embargos-declaracao"]),

        _ => new(
            PoloEscritorio.Indefinido,
            "Selecione o polo do escritório (Autor ou Réu)",
            "Defina de que lado o escritório atua para filtrar modelos e direcionar o diagnóstico jurídico.",
            [
                "No polo Autor, o foco é impulso, prova e execução.",
                "No polo Réu, o foco é defesa tempestiva, preliminares e controle de risco."
            ],
            ["procuracao", "hipossuficiencia", "juntada"])
    };

    public static PecaGeradaResult? Gerar(
        GerarPecaRequest req,
        ContatoComercial? contato,
        Processo? processo,
        string? nomeEscritorio,
        string? oabEscritorio)
    {
        var modelo = Modelos.FirstOrDefault(m => string.Equals(m.Id, req.ModeloId, StringComparison.OrdinalIgnoreCase));
        if (modelo is null) return null;

        var dataHoje = DateTime.Now.ToString("dd 'de' MMMM 'de' yyyy", CultureInfo.GetCultureInfo("pt-BR"));
        var mapa = new Dictionary<string, string?>
        {
            ["CLIENTE_NOME"] = contato?.Nome,
            ["CLIENTE_DOC"] = contato?.Documento,
            ["CLIENTE_ENDERECO"] = contato?.Observacoes,
            ["CLIENTE_EMAIL"] = contato?.Email,
            ["CLIENTE_TELEFONE"] = contato?.Telefone,
            ["PROCESSO_CNJ"] = !string.IsNullOrWhiteSpace(req.NumeroProcesso) ? req.NumeroProcesso : processo?.NumeroCnjFormatado,
            ["TRIBUNAL"] = !string.IsNullOrWhiteSpace(req.Tribunal) ? req.Tribunal : processo?.Tribunal,
            ["CLASSE"] = !string.IsNullOrWhiteSpace(req.Classe) ? req.Classe : processo?.Classe,
            ["ORGAO_JULGADOR"] = !string.IsNullOrWhiteSpace(req.OrgaoJulgador) ? req.OrgaoJulgador : processo?.OrgaoJulgador,
            ["ESCRITORIO_NOME"] = nomeEscritorio,
            ["ADVOGADO_OAB"] = oabEscritorio,
            ["COMPLEMENTO_FATOS"] = req.FatosOuComplemento,
            ["DATA_HOJE"] = dataHoje
        };

        var preenchidos = new List<string>();
        var pendentes = new List<string>();
        var texto = modelo.ConteudoTemplate;

        foreach (var (chave, valor) in mapa)
        {
            var token = "{{" + chave + "}}";
            if (!texto.Contains(token, StringComparison.Ordinal)) continue;

            if (!string.IsNullOrWhiteSpace(valor))
            {
                texto = texto.Replace(token, valor.Trim(), StringComparison.Ordinal);
                preenchidos.Add(chave);
            }
            else
            {
                texto = texto.Replace(token, $"[PREENCHER {chave}]", StringComparison.Ordinal);
                pendentes.Add(chave);
            }
        }

        return new PecaGeradaResult(
            modelo.Id,
            modelo.Titulo,
            modelo.BaseLegal,
            req.Polo,
            texto,
            preenchidos,
            pendentes,
            ObterDiagnosticoPorPolo(req.Polo));
    }
}
