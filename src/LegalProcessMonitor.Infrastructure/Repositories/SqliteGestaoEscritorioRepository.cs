using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using LegalProcessMonitor.Domain.Entities;
using LegalProcessMonitor.Domain.Interfaces;
using Microsoft.Data.Sqlite;

namespace LegalProcessMonitor.Infrastructure.Repositories;

public sealed class SqliteGestaoEscritorioRepository : IGestaoEscritorioRepository
{
    private readonly string _connectionString;

    public SqliteGestaoEscritorioRepository(string connectionString, bool semearDemoPadrao = false)
    {
        _connectionString = connectionString ?? throw new ArgumentNullException(nameof(connectionString));
        InicializarBanco(semearDemoPadrao);
    }

    private void InicializarBanco(bool semearDemoPadrao)
    {
        using var conn = new SqliteConnection(_connectionString);
        conn.Open();

        using var pragma = conn.CreateCommand();
        pragma.CommandText = "PRAGMA journal_mode=WAL; PRAGMA foreign_keys=ON;";
        pragma.ExecuteNonQuery();

        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            CREATE TABLE IF NOT EXISTS contatos_comerciais (
                id TEXT PRIMARY KEY,
                tenant_id TEXT NOT NULL,
                tipo INTEGER NOT NULL,
                nome TEXT NOT NULL,
                documento TEXT NULL,
                email TEXT NULL,
                telefone TEXT NULL,
                categoria TEXT NULL,
                numero_processo_principal TEXT NULL,
                observacoes TEXT NULL,
                criado_em_utc TEXT NOT NULL,
                atualizado_em_utc TEXT NOT NULL
            );
            CREATE INDEX IF NOT EXISTS idx_contatos_tenant ON contatos_comerciais (tenant_id, tipo);

            CREATE TABLE IF NOT EXISTS lancamentos_financeiros (
                id TEXT PRIMARY KEY,
                tenant_id TEXT NOT NULL,
                tipo INTEGER NOT NULL,
                status INTEGER NOT NULL,
                descricao TEXT NOT NULL,
                valor TEXT NOT NULL,
                data_vencimento TEXT NOT NULL,
                categoria TEXT NULL,
                contato_id TEXT NULL,
                contato_nome TEXT NULL,
                numero_processo TEXT NULL,
                criado_em_utc TEXT NOT NULL,
                atualizado_em_utc TEXT NOT NULL,
                FOREIGN KEY (contato_id) REFERENCES contatos_comerciais(id) ON DELETE SET NULL
            );
            CREATE INDEX IF NOT EXISTS idx_lancamentos_tenant ON lancamentos_financeiros (tenant_id, data_vencimento);
            """;
        cmd.ExecuteNonQuery();

        if (semearDemoPadrao)
        {
            SemearDadosDemoSeVazio(conn);
        }
    }

    private static void SemearDadosDemoSeVazio(SqliteConnection conn)
    {
        using var check = conn.CreateCommand();
        check.CommandText = "SELECT COUNT(1) FROM contatos_comerciais WHERE tenant_id = 'escritorio-ferreira';";
        var count = Convert.ToInt32(check.ExecuteScalar(), CultureInfo.InvariantCulture);
        if (count > 0) return;

        var agora = DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture);

        using var insert = conn.CreateCommand();
        insert.CommandText = """
            INSERT INTO contatos_comerciais
                (id, tenant_id, tipo, nome, documento, email, telefone, categoria, numero_processo_principal, observacoes, criado_em_utc, atualizado_em_utc)
            VALUES
                ('cli-demo-01', 'escritorio-ferreira', 0, 'Alpha Logística Ltda', '12.345.678/0001-90', 'juridico@alphalog.example', '(21) 99999-1001', 'Pessoa Jurídica', '2101760-84.2025.8.26.0000', 'Cliente recorrente — contencioso cível.', @agora, @agora),
                ('for-demo-01', 'escritorio-ferreira', 1, 'Cálculos Periciais Silva', '98.765.432/0001-10', 'pericia@silvacalc.example', '(11) 98888-2002', 'Perito / Assistente Técnico', '2101760-84.2025.8.26.0000', 'Laudos contábeis e atualização monetária.', @agora, @agora);

            INSERT INTO lancamentos_financeiros
                (id, tenant_id, tipo, status, descricao, valor, data_vencimento, categoria, contato_id, contato_nome, numero_processo, criado_em_utc, atualizado_em_utc)
            VALUES
                ('lan-demo-01', 'escritorio-ferreira', 0, 1, 'Honorários iniciais — Agravo TJSP', '8500.00', '2026-12-10', 'Honorários', 'cli-demo-01', 'Alpha Logística Ltda', '2101760-84.2025.8.26.0000', @agora, @agora),
                ('lan-demo-02', 'escritorio-ferreira', 0, 0, 'Honorários de êxito (parcela 1/2)', '6000.00', '2027-01-15', 'Honorários', 'cli-demo-01', 'Alpha Logística Ltda', '2101760-84.2025.8.26.0000', @agora, @agora),
                ('lan-demo-03', 'escritorio-ferreira', 1, 1, 'Laudo contábil e parecer técnico', '1450.00', '2026-12-18', 'Perícia / Custas', 'for-demo-01', 'Cálculos Periciais Silva', '2101760-84.2025.8.26.0000', @agora, @agora);
            """;
        insert.Parameters.AddWithValue("@agora", agora);
        insert.ExecuteNonQuery();
    }

    public async Task<IReadOnlyList<ContatoComercial>> ListarContatosAsync(string tenantId, TipoContatoComercial? tipo = null, CancellationToken ct = default)
    {
        var tenant = TenantValidador.NormalizarEValidar(tenantId);
        var list = new List<ContatoComercial>();

        await using var conn = new SqliteConnection(_connectionString);
        await conn.OpenAsync(ct);

        await using var cmd = conn.CreateCommand();
        cmd.CommandText = tipo.HasValue
            ? "SELECT id, tenant_id, tipo, nome, documento, email, telefone, categoria, numero_processo_principal, observacoes, criado_em_utc, atualizado_em_utc FROM contatos_comerciais WHERE tenant_id = @tenant AND tipo = @tipo ORDER BY nome ASC;"
            : "SELECT id, tenant_id, tipo, nome, documento, email, telefone, categoria, numero_processo_principal, observacoes, criado_em_utc, atualizado_em_utc FROM contatos_comerciais WHERE tenant_id = @tenant ORDER BY tipo ASC, nome ASC;";
        cmd.Parameters.AddWithValue("@tenant", tenant);
        if (tipo.HasValue)
            cmd.Parameters.AddWithValue("@tipo", (int)tipo.Value);

        await using var reader = await cmd.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            list.Add(MapContato(reader));
        }
        return list;
    }

    public async Task<ContatoComercial?> ObterContatoAsync(string tenantId, string id, CancellationToken ct = default)
    {
        var tenant = TenantValidador.NormalizarEValidar(tenantId);
        await using var conn = new SqliteConnection(_connectionString);
        await conn.OpenAsync(ct);

        await using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT id, tenant_id, tipo, nome, documento, email, telefone, categoria, numero_processo_principal, observacoes, criado_em_utc, atualizado_em_utc FROM contatos_comerciais WHERE tenant_id = @tenant AND id = @id LIMIT 1;";
        cmd.Parameters.AddWithValue("@tenant", tenant);
        cmd.Parameters.AddWithValue("@id", id);

        await using var reader = await cmd.ExecuteReaderAsync(ct);
        return await reader.ReadAsync(ct) ? MapContato(reader) : null;
    }

    public async Task<ContatoComercial> SalvarContatoAsync(ContatoComercial contato, CancellationToken ct = default)
    {
        var tenant = TenantValidador.NormalizarEValidar(contato.TenantId);
        var id = string.IsNullOrWhiteSpace(contato.Id) ? Guid.NewGuid().ToString("N")[..12] : contato.Id.Trim();
        var agora = DateTime.UtcNow;
        var criado = contato.CriadoEmUtc == default ? agora : contato.CriadoEmUtc;
        var salvo = contato with { Id = id, TenantId = tenant, CriadoEmUtc = criado, AtualizadoEmUtc = agora };

        await using var conn = new SqliteConnection(_connectionString);
        await conn.OpenAsync(ct);

        await using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            INSERT INTO contatos_comerciais
                (id, tenant_id, tipo, nome, documento, email, telefone, categoria, numero_processo_principal, observacoes, criado_em_utc, atualizado_em_utc)
            VALUES
                (@id, @tenant, @tipo, @nome, @doc, @email, @tel, @cat, @proc, @obs, @criado, @atualizado)
            ON CONFLICT(id) DO UPDATE SET
                tipo = excluded.tipo,
                nome = excluded.nome,
                documento = excluded.documento,
                email = excluded.email,
                telefone = excluded.telefone,
                categoria = excluded.categoria,
                numero_processo_principal = excluded.numero_processo_principal,
                observacoes = excluded.observacoes,
                atualizado_em_utc = excluded.atualizado_em_utc
            WHERE contatos_comerciais.tenant_id = excluded.tenant_id;
            """;
        cmd.Parameters.AddWithValue("@id", salvo.Id);
        cmd.Parameters.AddWithValue("@tenant", salvo.TenantId);
        cmd.Parameters.AddWithValue("@tipo", (int)salvo.Tipo);
        cmd.Parameters.AddWithValue("@nome", salvo.Nome);
        cmd.Parameters.AddWithValue("@doc", (object?)salvo.Documento ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@email", (object?)salvo.Email ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@tel", (object?)salvo.Telefone ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@cat", (object?)salvo.Categoria ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@proc", (object?)salvo.NumeroProcessoPrincipal ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@obs", (object?)salvo.Observacoes ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@criado", salvo.CriadoEmUtc.ToString("O", CultureInfo.InvariantCulture));
        cmd.Parameters.AddWithValue("@atualizado", salvo.AtualizadoEmUtc.ToString("O", CultureInfo.InvariantCulture));

        await cmd.ExecuteNonQueryAsync(ct);
        return salvo;
    }

    public async Task<bool> RemoverContatoAsync(string tenantId, string id, CancellationToken ct = default)
    {
        var tenant = TenantValidador.NormalizarEValidar(tenantId);
        await using var conn = new SqliteConnection(_connectionString);
        await conn.OpenAsync(ct);

        await using var cmd = conn.CreateCommand();
        cmd.CommandText = "DELETE FROM contatos_comerciais WHERE tenant_id = @tenant AND id = @id;";
        cmd.Parameters.AddWithValue("@tenant", tenant);
        cmd.Parameters.AddWithValue("@id", id);

        return await cmd.ExecuteNonQueryAsync(ct) > 0;
    }

    public async Task<IReadOnlyList<LancamentoFinanceiro>> ListarLancamentosAsync(string tenantId, TipoLancamentoFinanceiro? tipo = null, CancellationToken ct = default)
    {
        var tenant = TenantValidador.NormalizarEValidar(tenantId);
        var list = new List<LancamentoFinanceiro>();

        await using var conn = new SqliteConnection(_connectionString);
        await conn.OpenAsync(ct);

        await using var cmd = conn.CreateCommand();
        cmd.CommandText = tipo.HasValue
            ? "SELECT id, tenant_id, tipo, status, descricao, valor, data_vencimento, categoria, contato_id, contato_nome, numero_processo, criado_em_utc, atualizado_em_utc FROM lancamentos_financeiros WHERE tenant_id = @tenant AND tipo = @tipo ORDER BY data_vencimento DESC;"
            : "SELECT id, tenant_id, tipo, status, descricao, valor, data_vencimento, categoria, contato_id, contato_nome, numero_processo, criado_em_utc, atualizado_em_utc FROM lancamentos_financeiros WHERE tenant_id = @tenant ORDER BY data_vencimento DESC;";
        cmd.Parameters.AddWithValue("@tenant", tenant);
        if (tipo.HasValue)
            cmd.Parameters.AddWithValue("@tipo", (int)tipo.Value);

        await using var reader = await cmd.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            list.Add(MapLancamento(reader));
        }
        return list;
    }

    public async Task<LancamentoFinanceiro> SalvarLancamentoAsync(LancamentoFinanceiro lancamento, CancellationToken ct = default)
    {
        var tenant = TenantValidador.NormalizarEValidar(lancamento.TenantId);
        var id = string.IsNullOrWhiteSpace(lancamento.Id) ? Guid.NewGuid().ToString("N")[..12] : lancamento.Id.Trim();
        var agora = DateTime.UtcNow;
        var criado = lancamento.CriadoEmUtc == default ? agora : lancamento.CriadoEmUtc;
        var salvo = lancamento with { Id = id, TenantId = tenant, CriadoEmUtc = criado, AtualizadoEmUtc = agora };

        await using var conn = new SqliteConnection(_connectionString);
        await conn.OpenAsync(ct);

        await using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            INSERT INTO lancamentos_financeiros
                (id, tenant_id, tipo, status, descricao, valor, data_vencimento, categoria, contato_id, contato_nome, numero_processo, criado_em_utc, atualizado_em_utc)
            VALUES
                (@id, @tenant, @tipo, @status, @desc, @valor, @venc, @cat, @contatoId, @contatoNome, @proc, @criado, @atualizado)
            ON CONFLICT(id) DO UPDATE SET
                tipo = excluded.tipo,
                status = excluded.status,
                descricao = excluded.descricao,
                valor = excluded.valor,
                data_vencimento = excluded.data_vencimento,
                categoria = excluded.categoria,
                contato_id = excluded.contato_id,
                contato_nome = excluded.contato_nome,
                numero_processo = excluded.numero_processo,
                atualizado_em_utc = excluded.atualizado_em_utc
            WHERE lancamentos_financeiros.tenant_id = excluded.tenant_id;
            """;
        cmd.Parameters.AddWithValue("@id", salvo.Id);
        cmd.Parameters.AddWithValue("@tenant", salvo.TenantId);
        cmd.Parameters.AddWithValue("@tipo", (int)salvo.Tipo);
        cmd.Parameters.AddWithValue("@status", (int)salvo.Status);
        cmd.Parameters.AddWithValue("@desc", salvo.Descricao);
        cmd.Parameters.AddWithValue("@valor", salvo.Valor.ToString("F2", CultureInfo.InvariantCulture));
        cmd.Parameters.AddWithValue("@venc", salvo.DataVencimento.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        cmd.Parameters.AddWithValue("@cat", (object?)salvo.Categoria ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@contatoId", (object?)salvo.ContatoId ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@contatoNome", (object?)salvo.ContatoNome ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@proc", (object?)salvo.NumeroProcesso ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@criado", salvo.CriadoEmUtc.ToString("O", CultureInfo.InvariantCulture));
        cmd.Parameters.AddWithValue("@atualizado", salvo.AtualizadoEmUtc.ToString("O", CultureInfo.InvariantCulture));

        await cmd.ExecuteNonQueryAsync(ct);
        return salvo;
    }

    public async Task<bool> RemoverLancamentoAsync(string tenantId, string id, CancellationToken ct = default)
    {
        var tenant = TenantValidador.NormalizarEValidar(tenantId);
        await using var conn = new SqliteConnection(_connectionString);
        await conn.OpenAsync(ct);

        await using var cmd = conn.CreateCommand();
        cmd.CommandText = "DELETE FROM lancamentos_financeiros WHERE tenant_id = @tenant AND id = @id;";
        cmd.Parameters.AddWithValue("@tenant", tenant);
        cmd.Parameters.AddWithValue("@id", id);

        return await cmd.ExecuteNonQueryAsync(ct) > 0;
    }

    public async Task<ResumoFinanceiroEscritorio> ObterResumoFinanceiroAsync(string tenantId, CancellationToken ct = default)
    {
        var contatos = await ListarContatosAsync(tenantId, null, ct);
        var lancamentos = await ListarLancamentosAsync(tenantId, null, ct);

        decimal recPagas = 0, recPend = 0, despPagas = 0, despPend = 0;
        foreach (var l in lancamentos)
        {
            if (l.Status == StatusLancamentoFinanceiro.Cancelado) continue;
            if (l.Tipo == TipoLancamentoFinanceiro.Receita)
            {
                if (l.Status == StatusLancamentoFinanceiro.Pago) recPagas += l.Valor;
                else recPend += l.Valor;
            }
            else
            {
                if (l.Status == StatusLancamentoFinanceiro.Pago) despPagas += l.Valor;
                else despPend += l.Valor;
            }
        }

        var totalClientes = 0;
        var totalFornecedores = 0;
        foreach (var c in contatos)
        {
            if (c.Tipo == TipoContatoComercial.Cliente) totalClientes++;
            else totalFornecedores++;
        }

        return new ResumoFinanceiroEscritorio(
            TotalReceitasPagas: recPagas,
            TotalReceitasPendentes: recPend,
            TotalDespesasPagas: despPagas,
            TotalDespesasPendentes: despPend,
            SaldoRealizado: recPagas - despPagas,
            SaldoProjetado: (recPagas + recPend) - (despPagas + despPend),
            TotalClientes: totalClientes,
            TotalFornecedores: totalFornecedores);
    }

    public async Task<IReadOnlyList<RentabilidadeProcesso>> ObterRentabilidadePorProcessoAsync(string tenantId, CancellationToken ct = default)
    {
        var lancamentos = await ListarLancamentosAsync(tenantId, null, ct);

        return lancamentos
            .Where(l => l.Status != StatusLancamentoFinanceiro.Cancelado && !string.IsNullOrWhiteSpace(l.NumeroProcesso))
            .GroupBy(l => l.NumeroProcesso!.Trim(), StringComparer.OrdinalIgnoreCase)
            .Select(g =>
            {
                decimal recPagas = 0, recPend = 0, despPagas = 0, despPend = 0;
                foreach (var l in g)
                {
                    if (l.Tipo == TipoLancamentoFinanceiro.Receita)
                    {
                        if (l.Status == StatusLancamentoFinanceiro.Pago) recPagas += l.Valor;
                        else recPend += l.Valor;
                    }
                    else
                    {
                        if (l.Status == StatusLancamentoFinanceiro.Pago) despPagas += l.Valor;
                        else despPend += l.Valor;
                    }
                }

                var margemReal = recPagas - despPagas;
                var margemProj = (recPagas + recPend) - (despPagas + despPend);
                decimal? pct = recPagas > 0 ? Math.Round((margemReal / recPagas) * 100m, 1) : null;

                return new RentabilidadeProcesso(
                    NumeroProcesso: g.Key,
                    ReceitasPagas: recPagas,
                    ReceitasPendentes: recPend,
                    DespesasPagas: despPagas,
                    DespesasPendentes: despPend,
                    MargemRealizada: margemReal,
                    MargemProjetada: margemProj,
                    PercentualMargemRealizada: pct,
                    TotalLancamentos: g.Count());
            })
            .OrderByDescending(r => r.MargemRealizada)
            .ToList();
    }

    private static ContatoComercial MapContato(SqliteDataReader r) => new(
        Id: r.GetString(0),
        TenantId: r.GetString(1),
        Tipo: (TipoContatoComercial)r.GetInt32(2),
        Nome: r.GetString(3),
        Documento: r.IsDBNull(4) ? null : r.GetString(4),
        Email: r.IsDBNull(5) ? null : r.GetString(5),
        Telefone: r.IsDBNull(6) ? null : r.GetString(6),
        Categoria: r.IsDBNull(7) ? null : r.GetString(7),
        NumeroProcessoPrincipal: r.IsDBNull(8) ? null : r.GetString(8),
        Observacoes: r.IsDBNull(9) ? null : r.GetString(9),
        CriadoEmUtc: DateTime.Parse(r.GetString(10), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind),
        AtualizadoEmUtc: DateTime.Parse(r.GetString(11), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind));

    private static LancamentoFinanceiro MapLancamento(SqliteDataReader r) => new(
        Id: r.GetString(0),
        TenantId: r.GetString(1),
        Tipo: (TipoLancamentoFinanceiro)r.GetInt32(2),
        Status: (StatusLancamentoFinanceiro)r.GetInt32(3),
        Descricao: r.GetString(4),
        Valor: decimal.Parse(r.GetString(5), CultureInfo.InvariantCulture),
        DataVencimento: DateOnly.ParseExact(r.GetString(6), "yyyy-MM-dd", CultureInfo.InvariantCulture),
        Categoria: r.IsDBNull(7) ? null : r.GetString(7),
        ContatoId: r.IsDBNull(8) ? null : r.GetString(8),
        ContatoNome: r.IsDBNull(9) ? null : r.GetString(9),
        NumeroProcesso: r.IsDBNull(10) ? null : r.GetString(10),
        CriadoEmUtc: DateTime.Parse(r.GetString(11), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind),
        AtualizadoEmUtc: DateTime.Parse(r.GetString(12), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind));
}
