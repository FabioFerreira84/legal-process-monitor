using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using LegalProcessMonitor.Domain.Entities;
using LegalProcessMonitor.Domain.Interfaces;
using Microsoft.Data.Sqlite;

namespace LegalProcessMonitor.Infrastructure.Repositories;

public sealed class SqliteProdutividadeRepository : IProdutividadeRepository
{
    private readonly string _connectionString;

    public SqliteProdutividadeRepository(string connectionString)
    {
        _connectionString = string.IsNullOrWhiteSpace(connectionString)
            ? "Data Source=legalmonitor.db"
            : connectionString;
        GarantirEsquema();
    }

    private void GarantirEsquema()
    {
        using var conn = new SqliteConnection(_connectionString);
        conn.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            PRAGMA journal_mode=WAL;
            CREATE TABLE IF NOT EXISTS visoes_salvas (
                id TEXT PRIMARY KEY,
                tenant_id TEXT NOT NULL,
                usuario_id TEXT NOT NULL,
                modulo TEXT NOT NULL,
                nome TEXT NOT NULL,
                filtros_json TEXT NOT NULL,
                criado_em_utc TEXT NOT NULL
            );
            CREATE INDEX IF NOT EXISTS ix_visoes_tenant_user ON visoes_salvas(tenant_id, usuario_id, modulo);

            CREATE TABLE IF NOT EXISTS notas_processo (
                id TEXT PRIMARY KEY,
                tenant_id TEXT NOT NULL,
                numero_cnj_limpo TEXT NOT NULL,
                autor TEXT NOT NULL,
                conteudo TEXT NOT NULL,
                versao INTEGER NOT NULL,
                criado_em_utc TEXT NOT NULL,
                atualizado_em_utc TEXT NOT NULL
            );
            CREATE INDEX IF NOT EXISTS ix_notas_tenant_cnj ON notas_processo(tenant_id, numero_cnj_limpo);

            CREATE TABLE IF NOT EXISTS notas_processo_historico (
                id TEXT PRIMARY KEY,
                nota_id TEXT NOT NULL,
                versao INTEGER NOT NULL,
                autor TEXT NOT NULL,
                conteudo TEXT NOT NULL,
                registrado_em_utc TEXT NOT NULL
            );
            CREATE INDEX IF NOT EXISTS ix_notas_hist_nota ON notas_processo_historico(nota_id, versao DESC);
            """;
        cmd.ExecuteNonQuery();
    }

    public async Task<IReadOnlyList<VisaoSalvaUsuario>> ListarVisoesAsync(
        string tenantId, string usuarioId, string? modulo = null, CancellationToken ct = default)
    {
        var itens = new List<VisaoSalvaUsuario>();
        await using var conn = new SqliteConnection(_connectionString);
        await conn.OpenAsync(ct);

        await using var cmd = conn.CreateCommand();
        cmd.CommandText = string.IsNullOrWhiteSpace(modulo)
            ? """
              SELECT id, tenant_id, usuario_id, modulo, nome, filtros_json, criado_em_utc
              FROM visoes_salvas
              WHERE tenant_id = $t AND usuario_id = $u
              ORDER BY criado_em_utc DESC;
              """
            : """
              SELECT id, tenant_id, usuario_id, modulo, nome, filtros_json, criado_em_utc
              FROM visoes_salvas
              WHERE tenant_id = $t AND usuario_id = $u AND modulo = $m
              ORDER BY criado_em_utc DESC;
              """;
        cmd.Parameters.AddWithValue("$t", tenantId.Trim().ToLowerInvariant());
        cmd.Parameters.AddWithValue("$u", usuarioId.Trim().ToLowerInvariant());
        if (!string.IsNullOrWhiteSpace(modulo))
            cmd.Parameters.AddWithValue("$m", modulo.Trim().ToLowerInvariant());

        await using var reader = await cmd.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            itens.Add(new VisaoSalvaUsuario(
                reader.GetString(0),
                reader.GetString(1),
                reader.GetString(2),
                reader.GetString(3),
                reader.GetString(4),
                reader.GetString(5),
                DateTime.Parse(reader.GetString(6)).ToUniversalTime()));
        }
        return itens;
    }

    public async Task<VisaoSalvaUsuario> SalvarVisaoAsync(VisaoSalvaUsuario visao, CancellationToken ct = default)
    {
        await using var conn = new SqliteConnection(_connectionString);
        await conn.OpenAsync(ct);
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            INSERT INTO visoes_salvas (id, tenant_id, usuario_id, modulo, nome, filtros_json, criado_em_utc)
            VALUES ($id, $t, $u, $m, $n, $f, $c);
            """;
        cmd.Parameters.AddWithValue("$id", visao.Id);
        cmd.Parameters.AddWithValue("$t", visao.TenantId.Trim().ToLowerInvariant());
        cmd.Parameters.AddWithValue("$u", visao.UsuarioId.Trim().ToLowerInvariant());
        cmd.Parameters.AddWithValue("$m", visao.Modulo.Trim().ToLowerInvariant());
        cmd.Parameters.AddWithValue("$n", visao.Nome.Trim());
        cmd.Parameters.AddWithValue("$f", visao.FiltrosJson);
        cmd.Parameters.AddWithValue("$c", visao.CriadoEmUtc.ToString("O"));
        await cmd.ExecuteNonQueryAsync(ct);
        return visao;
    }

    public async Task<bool> RemoverVisaoAsync(string tenantId, string usuarioId, string visaoId, CancellationToken ct = default)
    {
        await using var conn = new SqliteConnection(_connectionString);
        await conn.OpenAsync(ct);
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = "DELETE FROM visoes_salvas WHERE tenant_id = $t AND usuario_id = $u AND id = $id;";
        cmd.Parameters.AddWithValue("$t", tenantId.Trim().ToLowerInvariant());
        cmd.Parameters.AddWithValue("$u", usuarioId.Trim().ToLowerInvariant());
        cmd.Parameters.AddWithValue("$id", visaoId);
        return await cmd.ExecuteNonQueryAsync(ct) > 0;
    }

    public async Task<IReadOnlyList<NotaInternaProcesso>> ListarNotasProcessoAsync(
        string tenantId, string numeroCnjLimpo, CancellationToken ct = default)
    {
        var itens = new List<NotaInternaProcesso>();
        await using var conn = new SqliteConnection(_connectionString);
        await conn.OpenAsync(ct);
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT id, tenant_id, numero_cnj_limpo, autor, conteudo, versao, criado_em_utc, atualizado_em_utc
            FROM notas_processo
            WHERE tenant_id = $t AND numero_cnj_limpo = $cnj
            ORDER BY atualizado_em_utc DESC;
            """;
        cmd.Parameters.AddWithValue("$t", tenantId.Trim().ToLowerInvariant());
        cmd.Parameters.AddWithValue("$cnj", numeroCnjLimpo);

        await using var reader = await cmd.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            itens.Add(new NotaInternaProcesso(
                reader.GetString(0),
                reader.GetString(1),
                reader.GetString(2),
                reader.GetString(3),
                reader.GetString(4),
                reader.GetInt32(5),
                DateTime.Parse(reader.GetString(6)).ToUniversalTime(),
                DateTime.Parse(reader.GetString(7)).ToUniversalTime()));
        }
        return itens;
    }

    public async Task<NotaInternaProcesso> CriarNotaProcessoAsync(
        string tenantId, string numeroCnjLimpo, string autor, string conteudo, CancellationToken ct = default)
    {
        var agora = DateTime.UtcNow;
        var nota = new NotaInternaProcesso(
            Guid.NewGuid().ToString("N")[..16],
            tenantId.Trim().ToLowerInvariant(),
            numeroCnjLimpo,
            autor.Trim(),
            conteudo.Trim(),
            1,
            agora,
            agora);

        await using var conn = new SqliteConnection(_connectionString);
        await conn.OpenAsync(ct);
        await using var tx = (SqliteTransaction)await conn.BeginTransactionAsync(ct);

        await using (var cmd = conn.CreateCommand())
        {
            cmd.Transaction = tx;
            cmd.CommandText = """
                INSERT INTO notas_processo (id, tenant_id, numero_cnj_limpo, autor, conteudo, versao, criado_em_utc, atualizado_em_utc)
                VALUES ($id, $t, $cnj, $a, $c, $v, $dt, $dt);
                """;
            cmd.Parameters.AddWithValue("$id", nota.Id);
            cmd.Parameters.AddWithValue("$t", nota.TenantId);
            cmd.Parameters.AddWithValue("$cnj", nota.NumeroCnjLimpo);
            cmd.Parameters.AddWithValue("$a", nota.Autor);
            cmd.Parameters.AddWithValue("$c", nota.Conteudo);
            cmd.Parameters.AddWithValue("$v", nota.Versao);
            cmd.Parameters.AddWithValue("$dt", agora.ToString("O"));
            await cmd.ExecuteNonQueryAsync(ct);
        }

        await InserirHistoricoAsync(conn, tx, nota.Id, 1, nota.Autor, nota.Conteudo, agora, ct);
        await tx.CommitAsync(ct);
        return nota;
    }

    public async Task<NotaInternaProcesso?> AtualizarNotaProcessoAsync(
        string tenantId, string notaId, string autor, string conteudo, CancellationToken ct = default)
    {
        await using var conn = new SqliteConnection(_connectionString);
        await conn.OpenAsync(ct);
        await using var tx = (SqliteTransaction)await conn.BeginTransactionAsync(ct);

        int versaoAtual;
        string cnj;
        DateTime criadoEm;
        await using (var sel = conn.CreateCommand())
        {
            sel.Transaction = tx;
            sel.CommandText = """
                SELECT numero_cnj_limpo, versao, criado_em_utc
                FROM notas_processo
                WHERE id = $id AND tenant_id = $t;
                """;
            sel.Parameters.AddWithValue("$id", notaId);
            sel.Parameters.AddWithValue("$t", tenantId.Trim().ToLowerInvariant());
            await using var r = await sel.ExecuteReaderAsync(ct);
            if (!await r.ReadAsync(ct)) return null;
            cnj = r.GetString(0);
            versaoAtual = r.GetInt32(1);
            criadoEm = DateTime.Parse(r.GetString(2)).ToUniversalTime();
        }

        var novaVersao = versaoAtual + 1;
        var agora = DateTime.UtcNow;
        var limpoConteudo = conteudo.Trim();
        var limpoAutor = autor.Trim();

        await using (var upd = conn.CreateCommand())
        {
            upd.Transaction = tx;
            upd.CommandText = """
                UPDATE notas_processo
                SET autor = $a, conteudo = $c, versao = $v, atualizado_em_utc = $dt
                WHERE id = $id AND tenant_id = $t;
                """;
            upd.Parameters.AddWithValue("$a", limpoAutor);
            upd.Parameters.AddWithValue("$c", limpoConteudo);
            upd.Parameters.AddWithValue("$v", novaVersao);
            upd.Parameters.AddWithValue("$dt", agora.ToString("O"));
            upd.Parameters.AddWithValue("$id", notaId);
            upd.Parameters.AddWithValue("$t", tenantId.Trim().ToLowerInvariant());
            await upd.ExecuteNonQueryAsync(ct);
        }

        await InserirHistoricoAsync(conn, tx, notaId, novaVersao, limpoAutor, limpoConteudo, agora, ct);
        await tx.CommitAsync(ct);

        return new NotaInternaProcesso(notaId, tenantId.Trim().ToLowerInvariant(), cnj, limpoAutor, limpoConteudo, novaVersao, criadoEm, agora);
    }

    public async Task<IReadOnlyList<VersaoNotaHistorico>> ListarHistoricoNotaAsync(
        string tenantId, string notaId, CancellationToken ct = default)
    {
        var itens = new List<VersaoNotaHistorico>();
        await using var conn = new SqliteConnection(_connectionString);
        await conn.OpenAsync(ct);
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT h.id, h.nota_id, h.versao, h.autor, h.conteudo, h.registrado_em_utc
            FROM notas_processo_historico h
            INNER JOIN notas_processo n ON n.id = h.nota_id
            WHERE n.tenant_id = $t AND h.nota_id = $id
            ORDER BY h.versao DESC;
            """;
        cmd.Parameters.AddWithValue("$t", tenantId.Trim().ToLowerInvariant());
        cmd.Parameters.AddWithValue("$id", notaId);

        await using var r = await cmd.ExecuteReaderAsync(ct);
        while (await r.ReadAsync(ct))
        {
            itens.Add(new VersaoNotaHistorico(
                r.GetString(0),
                r.GetString(1),
                r.GetInt32(2),
                r.GetString(3),
                r.GetString(4),
                DateTime.Parse(r.GetString(5)).ToUniversalTime()));
        }
        return itens;
    }

    private static async Task InserirHistoricoAsync(
        SqliteConnection conn,
        SqliteTransaction tx,
        string notaId,
        int versao,
        string autor,
        string conteudo,
        DateTime agora,
        CancellationToken ct)
    {
        await using var cmd = conn.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = """
            INSERT INTO notas_processo_historico (id, nota_id, versao, autor, conteudo, registrado_em_utc)
            VALUES ($id, $n, $v, $a, $c, $dt);
            """;
        cmd.Parameters.AddWithValue("$id", Guid.NewGuid().ToString("N")[..16]);
        cmd.Parameters.AddWithValue("$n", notaId);
        cmd.Parameters.AddWithValue("$v", versao);
        cmd.Parameters.AddWithValue("$a", autor);
        cmd.Parameters.AddWithValue("$c", conteudo);
        cmd.Parameters.AddWithValue("$dt", agora.ToString("O"));
        await cmd.ExecuteNonQueryAsync(ct);
    }
}
