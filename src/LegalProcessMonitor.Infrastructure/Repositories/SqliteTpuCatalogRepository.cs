using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using LegalProcessMonitor.Domain.Entities;
using LegalProcessMonitor.Domain.Interfaces;
using Microsoft.Data.Sqlite;

namespace LegalProcessMonitor.Infrastructure.Repositories;

/// <summary>
/// Catálogo local SQLite das Tabelas Processuais Unificadas (TPU/CNJ — Resolução CNJ nº 46/2007).
/// Estrutura inspirada no pacote aberto abjur/tpur, sem dependência de runtime R.
/// </summary>
public sealed class SqliteTpuCatalogRepository : ITpuCatalogRepository
{
    private readonly string _connectionString;

    private static readonly IReadOnlyList<ItemTabelaTpu> SeedOficialTpu =
    [
        // === CLASSES PROCESSUAIS (CNJ TPU) ===
        new(7, TipoTabelaTpu.Classe, "Procedimento Comum Cível", null),
        new(32, TipoTabelaTpu.Classe, "Ação Civil Pública Cível", null),
        new(65, TipoTabelaTpu.Classe, "Ação Civil Pública", 32),
        new(120, TipoTabelaTpu.Classe, "Mandado de Segurança Cível", null),
        new(121, TipoTabelaTpu.Classe, "Mandado de Segurança Coletivo", null),
        new(156, TipoTabelaTpu.Classe, "Cumprimento de sentença", null),
        new(159, TipoTabelaTpu.Classe, "Execução de Título Extrajudicial", null),
        new(198, TipoTabelaTpu.Classe, "Apelação Cível", null),
        new(202, TipoTabelaTpu.Classe, "Agravo de Instrumento", null),
        new(204, TipoTabelaTpu.Classe, "Agravo Interno Cível", null),
        new(206, TipoTabelaTpu.Classe, "Embargos de Declaração Cível", null),
        new(212, TipoTabelaTpu.Classe, "Recurso Especial", null),
        new(213, TipoTabelaTpu.Classe, "Recurso Extraordinário", null),
        new(214, TipoTabelaTpu.Classe, "Agravo em Recurso Especial", null),
        new(283, TipoTabelaTpu.Classe, "Ação Penal - Procedimento Ordinário", null),
        new(307, TipoTabelaTpu.Classe, "Habeas Corpus Criminal", null),
        new(436, TipoTabelaTpu.Classe, "Procedimento do Juizado Especial Cível", null),
        new(985, TipoTabelaTpu.Classe, "Reclamação Trabalhista (Rito Ordinário)", null),
        new(1009, TipoTabelaTpu.Classe, "Recurso Ordinário Trabalhista", null),
        new(1116, TipoTabelaTpu.Classe, "Execução Fiscal", null),
        new(1208, TipoTabelaTpu.Classe, "Tutela Cautelar Antecedente", null),
        new(1215, TipoTabelaTpu.Classe, "Tutela Antecipada Antecedente", null),
        new(1706, TipoTabelaTpu.Classe, "Reintegração / Manutenção de Posse", null),
        new(1720, TipoTabelaTpu.Classe, "Monitória", null),
        new(12154, TipoTabelaTpu.Classe, "Execução de Título Extrajudicial contra a Fazenda Pública", 159),

        // === ASSUNTOS PROCESSUAIS (CNJ TPU) ===
        new(1156, TipoTabelaTpu.Assunto, "Responsabilidade Civil", null),
        new(7768, TipoTabelaTpu.Assunto, "Indenização por Dano Moral", 1156),
        new(7779, TipoTabelaTpu.Assunto, "Indenização por Dano Material", 1156),
        new(9580, TipoTabelaTpu.Assunto, "Obrigações", null),
        new(9587, TipoTabelaTpu.Assunto, "Espécies de Contratos", 9580),
        new(9607, TipoTabelaTpu.Assunto, "Contratos Bancários", 9587),
        new(10432, TipoTabelaTpu.Assunto, "Posse", null),
        new(10444, TipoTabelaTpu.Assunto, "Esbulho / Turbação / Ameaça", 10432),
        new(10435, TipoTabelaTpu.Assunto, "Propriedade", null),
        new(11806, TipoTabelaTpu.Assunto, "Defeito, nulidade ou anulação", 9580),
        new(11811, TipoTabelaTpu.Assunto, "Cláusulas Abusivas", 11806),
        new(10028, TipoTabelaTpu.Assunto, "Licitações e Contratos Administrativos", null),
        new(10370, TipoTabelaTpu.Assunto, "Imposto de Renda", null),
        new(5952, TipoTabelaTpu.Assunto, "Rescisão do Contrato de Trabalho", null),
        new(2086, TipoTabelaTpu.Assunto, "Horas Extras", null),
        new(12480, TipoTabelaTpu.Assunto, "Planos de Saúde", null),
        new(11808, TipoTabelaTpu.Assunto, "Fornecimento de Medicamentos", null),

        // === MOVIMENTOS PROCESSUAIS (CNJ TPU) ===
        new(26, TipoTabelaTpu.Movimento, "Distribuição", null),
        new(51, TipoTabelaTpu.Movimento, "Conclusão", null),
        new(60, TipoTabelaTpu.Movimento, "Expedição de documento", null),
        new(85, TipoTabelaTpu.Movimento, "Petição", null),
        new(92, TipoTabelaTpu.Movimento, "Publicação", null),
        new(123, TipoTabelaTpu.Movimento, "Remessa", null),
        new(132, TipoTabelaTpu.Movimento, "Recebimento", null),
        new(193, TipoTabelaTpu.Movimento, "Julgamento", null),
        new(219, TipoTabelaTpu.Movimento, "Procedência", 193),
        new(220, TipoTabelaTpu.Movimento, "Improcedência", 193),
        new(221, TipoTabelaTpu.Movimento, "Procedência em Parte", 193),
        new(237, TipoTabelaTpu.Movimento, "Provimento", 193),
        new(238, TipoTabelaTpu.Movimento, "Provimento em Parte", 193),
        new(239, TipoTabelaTpu.Movimento, "Não-Provimento", 193),
        new(246, TipoTabelaTpu.Movimento, "Arquivamento Definitivo", null),
        new(466, TipoTabelaTpu.Movimento, "Homologação de Acordo", 193),
        new(848, TipoTabelaTpu.Movimento, "Trânsito em julgado", null),
        new(920, TipoTabelaTpu.Movimento, "Obrigação de fazer", null),
        new(1061, TipoTabelaTpu.Movimento, "Disponibilização no Diário da Justiça Eletrônico", 92),
        new(11009, TipoTabelaTpu.Movimento, "Decisão", null),
        new(11010, TipoTabelaTpu.Movimento, "Despacho", null),
        new(12265, TipoTabelaTpu.Movimento, "Intimação", null),
        new(12266, TipoTabelaTpu.Movimento, "Citação", null)
    ];

    public SqliteTpuCatalogRepository(string connectionString)
    {
        _connectionString = string.IsNullOrWhiteSpace(connectionString)
            ? "Data Source=legalmonitor.db"
            : connectionString;

        InicializarESemear();
    }

    private void InicializarESemear()
    {
        using var conn = new SqliteConnection(_connectionString);
        conn.Open();

        using (var cmd = conn.CreateCommand())
        {
            cmd.CommandText = @"
                PRAGMA journal_mode=WAL;
                PRAGMA busy_timeout=5000;

                CREATE TABLE IF NOT EXISTS tpu_catalogo (
                    codigo INTEGER NOT NULL,
                    tipo INTEGER NOT NULL,
                    nome TEXT NOT NULL,
                    nome_normalizado TEXT NOT NULL,
                    codigo_pai INTEGER NULL,
                    PRIMARY KEY (codigo, tipo)
                );

                CREATE INDEX IF NOT EXISTS idx_tpu_tipo_nome ON tpu_catalogo(tipo, nome_normalizado);
            ";
            cmd.ExecuteNonQuery();
        }

        using var tx = conn.BeginTransaction();
        using var upsert = conn.CreateCommand();
        upsert.Transaction = tx;
        upsert.CommandText = @"
            INSERT OR IGNORE INTO tpu_catalogo (codigo, tipo, nome, nome_normalizado, codigo_pai)
            VALUES ($codigo, $tipo, $nome, $nome_norm, $codigo_pai);
        ";

        var pCodigo = upsert.Parameters.Add("$codigo", SqliteType.Integer);
        var pTipo = upsert.Parameters.Add("$tipo", SqliteType.Integer);
        var pNome = upsert.Parameters.Add("$nome", SqliteType.Text);
        var pNomeNorm = upsert.Parameters.Add("$nome_norm", SqliteType.Text);
        var pPai = upsert.Parameters.Add("$codigo_pai", SqliteType.Integer);

        foreach (var item in SeedOficialTpu)
        {
            pCodigo.Value = item.Codigo;
            pTipo.Value = (int)item.Tipo;
            pNome.Value = item.Nome;
            pNomeNorm.Value = Normalizar(item.Nome);
            pPai.Value = item.CodigoPai.HasValue ? item.CodigoPai.Value : DBNull.Value;
            upsert.ExecuteNonQuery();
        }

        tx.Commit();
    }

    public async Task<IReadOnlyList<ItemTabelaTpu>> BuscarAsync(
        string? termo,
        TipoTabelaTpu? tipo = null,
        int limite = 20,
        CancellationToken ct = default)
    {
        var limiteAjustado = Math.Clamp(limite, 1, 100);
        var termoNorm = string.IsNullOrWhiteSpace(termo) ? null : Normalizar(termo);
        var ehCodigo = int.TryParse(termo?.Trim(), out var codigoBuscado);

        await using var conn = new SqliteConnection(_connectionString);
        await conn.OpenAsync(ct);

        await using var cmd = conn.CreateCommand();
        var sql = new StringBuilder("SELECT codigo, tipo, nome, codigo_pai FROM tpu_catalogo WHERE 1=1");

        if (tipo.HasValue)
        {
            sql.Append(" AND tipo = $tipo");
            cmd.Parameters.AddWithValue("$tipo", (int)tipo.Value);
        }

        if (ehCodigo)
        {
            sql.Append(" AND (codigo = $codigo OR nome_normalizado LIKE $like)");
            cmd.Parameters.AddWithValue("$codigo", codigoBuscado);
            cmd.Parameters.AddWithValue("$like", $"%{termoNorm}%");
        }
        else if (!string.IsNullOrEmpty(termoNorm))
        {
            sql.Append(" AND nome_normalizado LIKE $like");
            cmd.Parameters.AddWithValue("$like", $"%{termoNorm}%");
        }

        sql.Append(" ORDER BY tipo ASC, codigo ASC LIMIT $limite");
        cmd.Parameters.AddWithValue("$limite", limiteAjustado);
        cmd.CommandText = sql.ToString();

        var lista = new List<ItemTabelaTpu>();
        await using var reader = await cmd.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            lista.Add(Mapear(reader));
        }

        return lista;
    }

    public async Task<ItemTabelaTpu?> ObterPorCodigoAsync(
        int codigo,
        TipoTabelaTpu? tipo = null,
        CancellationToken ct = default)
    {
        await using var conn = new SqliteConnection(_connectionString);
        await conn.OpenAsync(ct);

        await using var cmd = conn.CreateCommand();
        var sql = "SELECT codigo, tipo, nome, codigo_pai FROM tpu_catalogo WHERE codigo = $codigo";
        cmd.Parameters.AddWithValue("$codigo", codigo);
        if (tipo.HasValue)
        {
            sql += " AND tipo = $tipo";
            cmd.Parameters.AddWithValue("$tipo", (int)tipo.Value);
        }
        sql += " ORDER BY tipo ASC LIMIT 1";
        cmd.CommandText = sql;

        await using var reader = await cmd.ExecuteReaderAsync(ct);
        return await reader.ReadAsync(ct) ? Mapear(reader) : null;
    }

    public async Task<int> ContarAsync(TipoTabelaTpu? tipo = null, CancellationToken ct = default)
    {
        await using var conn = new SqliteConnection(_connectionString);
        await conn.OpenAsync(ct);

        await using var cmd = conn.CreateCommand();
        if (tipo.HasValue)
        {
            cmd.CommandText = "SELECT COUNT(1) FROM tpu_catalogo WHERE tipo = $tipo";
            cmd.Parameters.AddWithValue("$tipo", (int)tipo.Value);
        }
        else
        {
            cmd.CommandText = "SELECT COUNT(1) FROM tpu_catalogo";
        }

        var result = await cmd.ExecuteScalarAsync(ct);
        return Convert.ToInt32(result, CultureInfo.InvariantCulture);
    }

    public async Task<int> ImportarLoteAsync(IReadOnlyList<ItemTabelaTpu> itens, CancellationToken ct = default)
    {
        if (itens is null || itens.Count == 0) return 0;

        await using var conn = new SqliteConnection(_connectionString);
        await conn.OpenAsync(ct);
        await using var tx = (SqliteTransaction)await conn.BeginTransactionAsync(ct);

        var inseridos = 0;
        foreach (var item in itens)
        {
            if (item.Codigo <= 0 || string.IsNullOrWhiteSpace(item.Nome)) continue;

            await using var cmd = conn.CreateCommand();
            cmd.Transaction = tx;
            cmd.CommandText = """
                INSERT INTO tpu_catalogo (codigo, tipo, nome, nome_normalizado, codigo_pai)
                VALUES ($codigo, $tipo, $nome, $nomeNorm, $pai)
                ON CONFLICT(codigo, tipo) DO UPDATE SET
                    nome = excluded.nome,
                    nome_normalizado = excluded.nome_normalizado,
                    codigo_pai = excluded.codigo_pai;
                """;
            cmd.Parameters.AddWithValue("$codigo", item.Codigo);
            cmd.Parameters.AddWithValue("$tipo", (int)item.Tipo);
            cmd.Parameters.AddWithValue("$nome", item.Nome.Trim());
            cmd.Parameters.AddWithValue("$nomeNorm", Normalizar(item.Nome));
            cmd.Parameters.AddWithValue("$pai", item.CodigoPai.HasValue ? item.CodigoPai.Value : DBNull.Value);
            await cmd.ExecuteNonQueryAsync(ct);
            inseridos++;
        }

        await tx.CommitAsync(ct);
        return inseridos;
    }

    private static ItemTabelaTpu Mapear(SqliteDataReader reader)
    {
        var codigo = reader.GetInt32(0);
        var tipo = (TipoTabelaTpu)reader.GetInt32(1);
        var nome = reader.GetString(2);
        int? codigoPai = reader.IsDBNull(3) ? null : reader.GetInt32(3);
        return new ItemTabelaTpu(codigo, tipo, nome, codigoPai);
    }

    private static string Normalizar(string texto)
    {
        var formD = texto.Trim().ToLowerInvariant().Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(formD.Length);
        foreach (var ch in formD)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(ch) != UnicodeCategory.NonSpacingMark)
            {
                sb.Append(ch);
            }
        }
        return sb.ToString().Normalize(NormalizationForm.FormC);
    }
}
