using System;
using System.Collections.Generic;
using Microsoft.Data.Sqlite;

namespace LegalProcessMonitor.Infrastructure.Repositories;

/// <summary>
/// Executor leve e idempotente de migrations versionadas para SQLite (tabela schema_migrations).
/// Garante evolução controlada do schema em vez de depender apenas de CREATE TABLE espalhado.
/// </summary>
public sealed class SqliteSchemaMigrator
{
    public sealed record Migration(int Version, string Description, string Sql);

    private static readonly IReadOnlyList<Migration> Migrations =
    [
        new(1, "Baseline schema_migrations e pragmas WAL", """
            CREATE TABLE IF NOT EXISTS _mig_baseline (id INTEGER PRIMARY KEY, note TEXT NOT NULL);
            """),
        new(2, "Indices de consulta para gestao multi-tenant", """
            CREATE INDEX IF NOT EXISTS ix_mig_contatos_tenant_nome ON contatos_comerciais(tenant_id, nome);
            CREATE INDEX IF NOT EXISTS ix_mig_lanc_tenant_venc ON lancamentos_financeiros(tenant_id, data_vencimento);
            """),
        new(3, "Tabela de magistrados e relatorias persistivel", """
            CREATE TABLE IF NOT EXISTS magistrados_catalogo (
                id TEXT PRIMARY KEY,
                nome TEXT NOT NULL,
                tribunal TEXT NOT NULL,
                vara_ou_camara TEXT NOT NULL,
                balcao_virtual_url TEXT NULL,
                atualizado_em_utc TEXT NOT NULL
            );
            CREATE INDEX IF NOT EXISTS ix_magistrados_tribunal ON magistrados_catalogo(tribunal);
            """)
    ];

    private static readonly object SyncLock = new();
    private readonly string _connectionString;

    public SqliteSchemaMigrator(string connectionString)
    {
        _connectionString = string.IsNullOrWhiteSpace(connectionString)
            ? "Data Source=legalmonitor.db"
            : connectionString;
    }

    public int AplicarPendentes()
    {
        lock (SyncLock)
        {
            return AplicarPendentesCore();
        }
    }

    private int AplicarPendentesCore()
    {
        using var conn = new SqliteConnection(_connectionString);
        conn.Open();

        // PRAGMA journal_mode=WAL não pode ser executado dentro de uma transação no SQLite
        using (var wal = conn.CreateCommand())
        {
            wal.CommandText = "PRAGMA journal_mode=WAL;";
            wal.ExecuteNonQuery();
        }

        using (var init = conn.CreateCommand())
        {
            init.CommandText = """
                CREATE TABLE IF NOT EXISTS schema_migrations (
                    version INTEGER PRIMARY KEY,
                    description TEXT NOT NULL,
                    applied_at_utc TEXT NOT NULL
                );
                """;
            init.ExecuteNonQuery();
        }

        var aplicadas = 0;
        foreach (var m in Migrations)
        {
            using var check = conn.CreateCommand();
            check.CommandText = "SELECT COUNT(1) FROM schema_migrations WHERE version = $v;";
            check.Parameters.AddWithValue("$v", m.Version);
            var exists = Convert.ToInt64(check.ExecuteScalar()) > 0;
            if (exists) continue;

            using var tx = conn.BeginTransaction();
            using (var run = conn.CreateCommand())
            {
                run.Transaction = tx;
                run.CommandText = m.Sql;
                try
                {
                    run.ExecuteNonQuery();
                }
                catch (SqliteException)
                {
                    // Tabela pode ainda não ter sido criada em DBs de teste isolados; registra apenas após garantir compatibilidade
                    if (m.Version == 2)
                    {
                        tx.Rollback();
                        continue;
                    }
                    throw;
                }
            }

            using (var rec = conn.CreateCommand())
            {
                rec.Transaction = tx;
                rec.CommandText = """
                    INSERT OR IGNORE INTO schema_migrations (version, description, applied_at_utc)
                    VALUES ($v, $d, $dt);
                    """;
                rec.Parameters.AddWithValue("$v", m.Version);
                rec.Parameters.AddWithValue("$d", m.Description);
                rec.Parameters.AddWithValue("$dt", DateTime.UtcNow.ToString("O"));
                rec.ExecuteNonQuery();
            }

            tx.Commit();
            aplicadas++;
        }

        return aplicadas;
    }
}
