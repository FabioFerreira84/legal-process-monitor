using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using LegalProcessMonitor.Domain.Entities;
using LegalProcessMonitor.Domain.Interfaces;
using Microsoft.Data.Sqlite;

namespace LegalProcessMonitor.Infrastructure.Repositories;

public sealed partial class SqliteWorkspaceRepository : IWorkspaceRepository
{
    private readonly string _connectionString;

    public SqliteWorkspaceRepository(string connectionString, bool semearDemoPadrao = false)
    {
        _connectionString = string.IsNullOrWhiteSpace(connectionString)
            ? "Data Source=legalmonitor.db"
            : connectionString;

        InicializarBanco();

        if (semearDemoPadrao)
        {
            SemearWorkspaceDemonstracaoSeVazio();
        }
    }

    private void InicializarBanco()
    {
        using var conn = new SqliteConnection(_connectionString);
        conn.Open();

        using var cmd = conn.CreateCommand();
        cmd.CommandText = @"
            PRAGMA journal_mode=WAL;
            PRAGMA busy_timeout=5000;

            CREATE TABLE IF NOT EXISTS workspace_config (
                tenant_id TEXT PRIMARY KEY,
                nome_escritorio TEXT NOT NULL,
                inscricoes_oab_json TEXT NOT NULL,
                webhook_url TEXT NULL,
                telegram_bot_token TEXT NULL,
                telegram_chat_id TEXT NULL,
                ativo INTEGER NOT NULL DEFAULT 1,
                ultima_sincronizacao_utc TEXT NULL
            );

            CREATE TABLE IF NOT EXISTS workspace_watchlist (
                tenant_id TEXT NOT NULL,
                numero_processo TEXT NOT NULL,
                classe TEXT NOT NULL,
                orgao_julgador TEXT NOT NULL,
                tribunal TEXT NOT NULL,
                total_movimentacoes INTEGER NOT NULL,
                adicionado_em_utc TEXT NOT NULL,
                tem_novidade INTEGER NOT NULL DEFAULT 0,
                PRIMARY KEY (tenant_id, numero_processo)
            );

            CREATE TABLE IF NOT EXISTS workspace_notas_juizo (
                tenant_id TEXT NOT NULL,
                chave_unidade TEXT NOT NULL,
                conteudo_nota TEXT NOT NULL,
                atualizado_em_utc TEXT NOT NULL,
                PRIMARY KEY (tenant_id, chave_unidade)
            );

            CREATE TABLE IF NOT EXISTS workspace_suspensoes_locais (
                id TEXT NOT NULL,
                tenant_id TEXT NOT NULL,
                data_iso TEXT NOT NULL,
                descricao TEXT NOT NULL,
                comarca_tribunal TEXT NOT NULL,
                criado_em_utc TEXT NOT NULL,
                PRIMARY KEY (tenant_id, id)
            );

            CREATE TABLE IF NOT EXISTS workspace_tarefas_kanban (
                id TEXT NOT NULL,
                tenant_id TEXT NOT NULL,
                numero_processo TEXT NOT NULL,
                titulo TEXT NOT NULL,
                descricao TEXT NOT NULL,
                responsavel TEXT NOT NULL,
                coluna INTEGER NOT NULL,
                prioridade INTEGER NOT NULL,
                prazo_fatal_iso TEXT NOT NULL,
                dias_prazo INTEGER NOT NULL,
                prazo_em_dobro INTEGER NOT NULL DEFAULT 0,
                numero_protocolo TEXT NULL,
                criado_em_utc TEXT NOT NULL,
                atualizado_em_utc TEXT NOT NULL,
                PRIMARY KEY (tenant_id, id)
            );

            CREATE TABLE IF NOT EXISTS workspace_radar_djen (
                id TEXT NOT NULL,
                tenant_id TEXT NOT NULL,
                oab_origem TEXT NOT NULL,
                numero_processo TEXT NOT NULL,
                tribunal TEXT NOT NULL,
                orgao_julgador TEXT NOT NULL,
                data_disponibilizacao_utc TEXT NOT NULL,
                tipo_comunicacao TEXT NOT NULL,
                teor_resumo TEXT NOT NULL,
                link_inteiro_teor TEXT NOT NULL,
                lida INTEGER NOT NULL DEFAULT 0,
                convertida_em_tarefa INTEGER NOT NULL DEFAULT 0,
                capturado_em_utc TEXT NOT NULL,
                PRIMARY KEY (tenant_id, id)
            );

            CREATE TABLE IF NOT EXISTS workspace_teses_juridicas (
                id TEXT NOT NULL,
                tenant_id TEXT NOT NULL,
                titulo TEXT NOT NULL,
                area_direito TEXT NOT NULL,
                eventos_gatilho_json TEXT NOT NULL,
                fundamentacao_legal TEXT NOT NULL,
                precedente_chave TEXT NOT NULL,
                modelo_argumentacao TEXT NOT NULL,
                total_usos INTEGER NOT NULL DEFAULT 0,
                ultimo_processo_aplicado TEXT NULL,
                atualizado_em_utc TEXT NOT NULL,
                PRIMARY KEY (tenant_id, id)
            );

            CREATE TABLE IF NOT EXISTS workspace_teses_aplicadas (
                id TEXT NOT NULL,
                tenant_id TEXT NOT NULL,
                tese_id TEXT NOT NULL,
                titulo_tese TEXT NOT NULL,
                numero_processo TEXT NOT NULL,
                evento_contexto TEXT NOT NULL,
                resultado_esperado_obtido TEXT NOT NULL,
                responsavel TEXT NOT NULL,
                aplicada_em_utc TEXT NOT NULL,
                PRIMARY KEY (tenant_id, id)
            );
        ";
        cmd.ExecuteNonQuery();
    }

    private void SemearWorkspaceDemonstracaoSeVazio()
    {
        const string tenantPadrao = "escritorio-ferreira";
        using var conn = new SqliteConnection(_connectionString);
        conn.Open();

        using var checkCmd = conn.CreateCommand();
        checkCmd.CommandText = "SELECT COUNT(1) FROM workspace_config WHERE tenant_id = $tenantId";
        checkCmd.Parameters.AddWithValue("$tenantId", tenantPadrao);
        var existe = Convert.ToInt32(checkCmd.ExecuteScalar(), CultureInfo.InvariantCulture) > 0;
        if (existe) return;

        SalvarConfigRadarAsync(new ConfigRadarOab(
            TenantId: tenantPadrao,
            NomeEscritorio: "Ferreira & Associados Advocacia Empresarial",
            InscricoesOab: new[] { "238470/SP" },
            WebhookUrl: null,
            TelegramBotToken: null,
            TelegramChatId: null,
            Ativo: true,
            UltimaSincronizacaoUtc: DateTime.UtcNow)).GetAwaiter().GetResult();

        SalvarItemWatchlistAsync(new ItemWatchlistTenant(
            TenantId: tenantPadrao,
            NumeroProcesso: "2101760-84.2025.8.26.0000",
            Classe: "Agravo de Instrumento",
            OrgaoJulgador: "24ª Câmara de Direito Privado",
            Tribunal: "TJSP",
            TotalMovimentacoesConhecidas: 28,
            AdicionadoEmUtc: DateTime.UtcNow,
            TemNovidade: true)).GetAwaiter().GetResult();

        SalvarTarefaAsync(new TarefaProcessual(
            Id: "kanban-stj-aresp-3319477",
            TenantId: tenantPadrao,
            NumeroProcesso: "2101760-84.2025.8.26.0000",
            Titulo: "Acompanhar distribuição e contrarrazões no AREsp 3319477/SP (STJ)",
            Descricao: "Disponibilizado no DJEN em 23/10/2026: distribuído ao Min. Antonio Carlos Ferreira (Presidência STJ).",
            Responsavel: "Dr. Fabio Ferreira (OAB/SP 238.470)",
            Coluna: StatusTarefaColuna.Intimacao,
            Prioridade: PrioridadeTarefa.Critica,
            PrazoFatal: new DateOnly(2026, 11, 18),
            DiasPrazo: 15,
            PrazoEmDobro: false,
            NumeroProtocolo: null,
            CriadoEmUtc: DateTime.UtcNow,
            AtualizadoEmUtc: DateTime.UtcNow)).GetAwaiter().GetResult();

        SalvarItensRadarLoteAsync(tenantPadrao, new[]
        {
            new ItemRadarDjen(
                Id: "djen-765092040",
                TenantId: tenantPadrao,
                OabOrigem: "238470/SP",
                NumeroProcesso: "2101760-84.2025.8.26.0000",
                Tribunal: "STJ",
                OrgaoJulgador: "Presidência do STJ",
                DataDisponibilizacao: new DateTime(2026, 10, 23, 0, 0, 0, DateTimeKind.Utc),
                TipoComunicacao: "Intimação de Distribuição (AREsp 3319477/SP)",
                TeorResumo: "PROCESSO DISTRIBUÍDO no STJ (AREsp 3319477/SP - Registro 2026/0380506-6) em 22/10/2026 ao Min. Presidente Antonio Carlos Ferreira. Agravante: Banco Bradesco S.A. Agravada: Cooperativa Agrícola Mista de Adamantina.",
                LinkInteiroTeor: "https://comunica.pje.jus.br",
                Lida: false,
                ConvertidaEmTarefa: true,
                CapturadoEmUtc: DateTime.UtcNow)
        }).GetAwaiter().GetResult();

        // Semeia o Banco de Teses Jurídicas do Escritório com teses reais de alta eficácia e vínculo real de uso
        SalvarTeseJuridicaAsync(new TeseJuridicaTenant(
            Id: "tese-stj-distinguishing-sumula-7",
            TenantId: tenantPadrao,
            Titulo: "Impugnação ao AREsp — Súmula 7/STJ vs. Revaloração Jurídica de Fatos Incontroversos",
            AreaDireito: "Processo Civil / Tribunais Superiores (STJ)",
            EventosGatilho: new[] { "AREsp", "REsp", "STJ", "Agravo em Recurso Especial", "Contrarrazões", "Distribuição", "Súmula 7" },
            FundamentacaoLegal: "Art. 1.029 e Art. 1.030, V, do CPC/2015; Súmula 7/STJ; Súmula 182/STJ",
            PrecedenteChave: "STJ — AgInt no AREsp 3319477/SP e Jurisprudência da Corte Especial (Súmula 182/STJ por ausência de impugnação específica aos fundamentos da decisão de inadmissibilidade)",
            ModeloArgumentacao: "1. Preliminar de Não Conhecimento (Súmula 182/STJ): a agravante limitou-se a repetir as razões do Recurso Especial sem infirmar especificamente todos os capítulos da decisão da Presidência de origem.\n2. Óbice da Súmula 7/STJ: a reversão do acórdão recorrido demandaria o reexame fático-probatório e a interpretação de cláusulas contratuais (Súmula 5/STJ), vedados na via estreita do apelo nobre.",
            TotalUsos: 4,
            UltimoProcessoAplicado: "2101760-84.2025.8.26.0000",
            AtualizadoEmUtc: DateTime.UtcNow)).GetAwaiter().GetResult();

        SalvarTeseJuridicaAsync(new TeseJuridicaTenant(
            Id: "tese-possessoria-requisitos-561-cpc",
            TenantId: tenantPadrao,
            Titulo: "Tutela Possessória de Urgência — Requisitos Cumulativos do Art. 561 do CPC e Periculum in Mora Inverso",
            AreaDireito: "Direito Civil / Possessórias e Agronegócio",
            EventosGatilho: new[] { "Esbulho", "Turbação", "Ameaça", "Agravo de Instrumento", "Reintegração de Posse", "Liminar", "Art. 561" },
            FundamentacaoLegal: "Arts. 300, 560, 561 e 562 do CPC/2015; Art. 1.210 do Código Civil",
            PrecedenteChave: "TJSP — 24ª Câmara de Direito Privado (Agravo de Instrumento nº 2101760-84.2025.8.26.0000 — Rel. Des. Pedro Paulo Maillet Preuss)",
            ModeloArgumentacao: "A concessão ou manutenção de liminar possessória inaudita altera exige prova documental inequívoca da posse anterior, do esbulho ou turbação praticado há menos de ano e dia (força nova) e da perda ou receio justo da posse (Art. 561, I a IV, do CPC), sob pena de irreversibilidade prática no ciclo produtivo agrícola (Art. 300, § 3º, do CPC).",
            TotalUsos: 7,
            UltimoProcessoAplicado: "2101760-84.2025.8.26.0000",
            AtualizadoEmUtc: DateTime.UtcNow)).GetAwaiter().GetResult();

        SalvarTeseJuridicaAsync(new TeseJuridicaTenant(
            Id: "tese-ms-tributario-prova-pre-constituida",
            TenantId: tenantPadrao,
            Titulo: "Mandado de Segurança Tributário — Direito Líquido e Certo, Declaração de Compensação (Tema 118/STJ) e Art. 485, IV do CPC",
            AreaDireito: "Direito Tributário / Processo Constitucional",
            EventosGatilho: new[] { "Mandado de Segurança", "Tributário", "Receita Federal", "TRF3", "Ausência das condições da ação", "Art. 485", "Prova pré-constituída" },
            FundamentacaoLegal: "Art. 5º, LXIX, da CF/88; Art. 1º e Art. 6º, § 5º, da Lei nº 12.016/2009; Súmula 213/STJ; Tema Repetitivo 118/STJ",
            PrecedenteChave: "STJ — Tema Repetitivo 118 (REsp 1.111.164/BA): Suficiência de documentos comprobatórios da condição de credor tributário para declaração do direito à compensação, reservando-se a apuração de valores para a fase administrativa/liquidação",
            ModeloArgumentacao: "Nos termos da Súmula 213/STJ e do Tema Repetitivo 118/STJ, quando o pedido em Mandado de Segurança visa o reconhecimento da matriz jurídica do indébito ou do direito à compensação tributária, mostra-se desnecessária dilação probatória contábil exauriente na fase cognitiva, bastando a comprovação documental da sujeição passiva tributária.",
            TotalUsos: 3,
            UltimoProcessoAplicado: "5000001-05.2023.4.03.6100",
            AtualizadoEmUtc: DateTime.UtcNow)).GetAwaiter().GetResult();

        SalvarTeseJuridicaAsync(new TeseJuridicaTenant(
            Id: "tese-execucao-sisbajud-menor-onerosidade",
            TenantId: tenantPadrao,
            Titulo: "Desbloqueio de Ativos SISBAJUD — Impenhorabilidade de Capital de Giro Essencial e Menor Onerosidade (Art. 805 CPC)",
            AreaDireito: "Execução Civil / Empresarial",
            EventosGatilho: new[] { "SISBAJUD", "Penhora", "Bloqueio", "Execução", "Cumprimento de Sentença", "Art. 805", "Art. 833" },
            FundamentacaoLegal: "Art. 805, parágrafo único, Art. 833, IV e X, e Art. 854, § 3º, do CPC/2015",
            PrecedenteChave: "STJ — Corte Especial (EREsp 1.874.222/DF) e 3ª Turma: Mitigação e proteção do capital de giro indispensável à continuidade da atividade empresarial comprovada documentalmente em 5 dias úteis (Art. 854, § 3º, CPC)",
            ModeloArgumentacao: "Requer-se a liberação imediata do excesso de constrição via SISBAJUD (Art. 854, § 3º, II, do CPC) ou a substituição da penhora em dinheiro por garantia idônea (fiança bancária/seguro garantia acrescido de 30% — Art. 835, § 2º, do CPC), demonstrando-se que o bloqueio de fluxo de caixa operacional inviabiliza a folha salarial e a atividade-fim da executada.",
            TotalUsos: 5,
            UltimoProcessoAplicado: "1006805-85.2025.8.26.0224",
            AtualizadoEmUtc: DateTime.UtcNow)).GetAwaiter().GetResult();

        RegistrarAplicacaoTeseAsync(new AplicacaoTeseProcesso(
            Id: "aplic-demo-001",
            TenantId: tenantPadrao,
            TeseId: "tese-possessoria-requisitos-561-cpc",
            TituloTese: "Tutela Possessória de Urgência — Requisitos Cumulativos do Art. 561 do CPC e Periculum in Mora Inverso",
            NumeroProcesso: "2101760-84.2025.8.26.0000",
            EventoContexto: "Julgamento Colegiado na 24ª Câmara de Direito Privado do TJSP",
            ResultadoEsperadoOuObtido: "Tese acolhida no Acórdão de 2º Grau — Recurso da parte adversa improvido por unanimidade",
            Responsavel: "Dr. Fabio Ferreira (OAB/SP 238.470)",
            AplicadaEmUtc: new DateTime(2025, 10, 15, 14, 0, 0, DateTimeKind.Utc))).GetAwaiter().GetResult();
    }

    public async Task<EstadoWorkspaceTenant> ObterEstadoWorkspaceAsync(string tenantId, CancellationToken ct = default)
    {
        var tenant = TenantValidador.NormalizarEValidar(tenantId);
        var config = await ObterConfigRadarInternoAsync(tenant, ct);
        var watchlist = await ListarWatchlistAsync(tenant, ct);
        var notas = await ListarNotasJuizoAsync(tenant, ct);
        var suspensoes = await ListarSuspensoesLocaisAsync(tenant, ct);
        var tarefas = await ListarTarefasAsync(tenant, ct);
        var radar = await ListarItensRadarAsync(tenant, ct);
        var teses = await ListarTesesJuridicasAsync(tenant, ct);
        var aplicacoes = await ListarAplicacoesTesesAsync(tenant, null, ct);

        return new EstadoWorkspaceTenant(
            TenantId: tenant,
            Configuracao: config,
            Watchlist: watchlist,
            NotasJuizo: notas,
            SuspensoesLocais: suspensoes,
            TarefasKanban: tarefas,
            ItensRadar: radar,
            TesesJuridicas: teses,
            HistoricoAplicacoesTeses: aplicacoes);
    }

    private async Task<ConfigRadarOab> ObterConfigRadarInternoAsync(string tenant, CancellationToken ct)
    {
        await using var conn = new SqliteConnection(_connectionString);
        await conn.OpenAsync(ct);

        await using var cmd = conn.CreateCommand();
        cmd.CommandText = @"
            SELECT nome_escritorio, inscricoes_oab_json, webhook_url, telegram_bot_token, telegram_chat_id, ativo, ultima_sincronizacao_utc
            FROM workspace_config
            WHERE tenant_id = $tenantId";
        cmd.Parameters.AddWithValue("$tenantId", tenant);

        await using var reader = await cmd.ExecuteReaderAsync(ct);
        if (await reader.ReadAsync(ct))
        {
            var oabsJson = reader.GetString(1);
            var oabs = JsonSerializer.Deserialize<List<string>>(oabsJson) ?? new List<string>();
            DateTime? ultSync = reader.IsDBNull(6)
                ? null
                : DateTime.Parse(reader.GetString(6), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind);

            return new ConfigRadarOab(
                TenantId: tenant,
                NomeEscritorio: reader.GetString(0),
                InscricoesOab: oabs,
                WebhookUrl: reader.IsDBNull(2) ? null : reader.GetString(2),
                TelegramBotToken: reader.IsDBNull(3) ? null : reader.GetString(3),
                TelegramChatId: reader.IsDBNull(4) ? null : reader.GetString(4),
                Ativo: reader.GetInt32(5) == 1,
                UltimaSincronizacaoUtc: ultSync);
        }

        return new ConfigRadarOab(
            TenantId: tenant,
            NomeEscritorio: $"Workspace {tenant}",
            InscricoesOab: Array.Empty<string>(),
            WebhookUrl: null,
            TelegramBotToken: null,
            TelegramChatId: null,
            Ativo: true,
            UltimaSincronizacaoUtc: null);
    }

    public async Task<ConfigRadarOab> SalvarConfigRadarAsync(ConfigRadarOab config, CancellationToken ct = default)
    {
        var tenant = TenantValidador.NormalizarEValidar(config.TenantId);
        await using var conn = new SqliteConnection(_connectionString);
        await conn.OpenAsync(ct);

        await using var cmd = conn.CreateCommand();
        cmd.CommandText = @"
            INSERT INTO workspace_config (tenant_id, nome_escritorio, inscricoes_oab_json, webhook_url, telegram_bot_token, telegram_chat_id, ativo, ultima_sincronizacao_utc)
            VALUES ($tenantId, $nome, $oabs, $webhook, $tgToken, $tgChat, $ativo, $ultSync)
            ON CONFLICT(tenant_id) DO UPDATE SET
                nome_escritorio = excluded.nome_escritorio,
                inscricoes_oab_json = excluded.inscricoes_oab_json,
                webhook_url = excluded.webhook_url,
                telegram_bot_token = excluded.telegram_bot_token,
                telegram_chat_id = excluded.telegram_chat_id,
                ativo = excluded.ativo,
                ultima_sincronizacao_utc = excluded.ultima_sincronizacao_utc;";

        cmd.Parameters.AddWithValue("$tenantId", tenant);
        cmd.Parameters.AddWithValue("$nome", config.NomeEscritorio ?? $"Workspace {tenant}");
        cmd.Parameters.AddWithValue("$oabs", JsonSerializer.Serialize(config.InscricoesOab ?? Array.Empty<string>()));
        cmd.Parameters.AddWithValue("$webhook", (object?)config.WebhookUrl ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$tgToken", (object?)config.TelegramBotToken ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$tgChat", (object?)config.TelegramChatId ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$ativo", config.Ativo ? 1 : 0);
        cmd.Parameters.AddWithValue("$ultSync", config.UltimaSincronizacaoUtc.HasValue
            ? config.UltimaSincronizacaoUtc.Value.ToString("O", CultureInfo.InvariantCulture)
            : DBNull.Value);

        await cmd.ExecuteNonQueryAsync(ct);
        return config with { TenantId = tenant };
    }
    public async Task<EstadoWorkspaceTenant> RestaurarSnapshotWorkspaceAsync(
        string tenantId,
        EstadoWorkspaceTenant snapshot,
        bool mesclarComExistente = true,
        CancellationToken ct = default)
    {
        var tenant = TenantValidador.NormalizarEValidar(tenantId);

        if (!mesclarComExistente)
        {
            await using var conn = new SqliteConnection(_connectionString);
            await conn.OpenAsync(ct);
            await using var cmd = conn.CreateCommand();
            cmd.CommandText = @"
                DELETE FROM workspace_watchlist WHERE tenant_id = $tenantId;
                DELETE FROM workspace_notas_juizo WHERE tenant_id = $tenantId;
                DELETE FROM workspace_suspensoes_locais WHERE tenant_id = $tenantId;
                DELETE FROM workspace_tarefas_kanban WHERE tenant_id = $tenantId;
                DELETE FROM workspace_radar_djen WHERE tenant_id = $tenantId;
                DELETE FROM workspace_teses_juridicas WHERE tenant_id = $tenantId;
                DELETE FROM workspace_teses_aplicadas WHERE tenant_id = $tenantId;";
            cmd.Parameters.AddWithValue("$tenantId", tenant);
            await cmd.ExecuteNonQueryAsync(ct);
        }

        if (snapshot.Configuracao is not null)
        {
            await SalvarConfigRadarAsync(snapshot.Configuracao with { TenantId = tenant }, ct);
        }

        if (snapshot.Watchlist is not null)
        {
            foreach (var item in snapshot.Watchlist)
            {
                await SalvarItemWatchlistAsync(item with { TenantId = tenant }, ct);
            }
        }

        if (snapshot.NotasJuizo is not null)
        {
            foreach (var kv in snapshot.NotasJuizo)
            {
                await SalvarNotaJuizoAsync(new NotaJuizoTenant(tenant, kv.Key, kv.Value, DateTime.UtcNow), ct);
            }
        }

        if (snapshot.SuspensoesLocais is not null)
        {
            foreach (var susp in snapshot.SuspensoesLocais)
            {
                await AdicionarSuspensaoLocalAsync(susp with { TenantId = tenant }, ct);
            }
        }

        if (snapshot.TarefasKanban is not null)
        {
            foreach (var tarefa in snapshot.TarefasKanban)
            {
                await SalvarTarefaAsync(tarefa with { TenantId = tenant }, ct);
            }
        }

        if (snapshot.ItensRadar is not null && snapshot.ItensRadar.Count > 0)
        {
            await SalvarItensRadarLoteAsync(tenant, snapshot.ItensRadar.Select(r => r with { TenantId = tenant }), ct);
        }

        if (snapshot.TesesJuridicas is not null)
        {
            foreach (var tese in snapshot.TesesJuridicas)
            {
                await SalvarTeseJuridicaAsync(tese with { TenantId = tenant }, ct);
            }
        }

        if (snapshot.HistoricoAplicacoesTeses is not null)
        {
            foreach (var ap in snapshot.HistoricoAplicacoesTeses)
            {
                await RegistrarAplicacaoTeseAsync(ap with { TenantId = tenant }, ct);
            }
        }

        return await ObterEstadoWorkspaceAsync(tenant, ct);
    }
}
