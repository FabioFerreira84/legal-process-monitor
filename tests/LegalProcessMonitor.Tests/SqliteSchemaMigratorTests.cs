using System;
using System.IO;
using LegalProcessMonitor.Infrastructure.Repositories;
using Microsoft.Data.Sqlite;
using Xunit;

namespace LegalProcessMonitor.Tests;

public sealed class SqliteSchemaMigratorTests : IDisposable
{
    private readonly string _tempDb = Path.Combine(Path.GetTempPath(), $"lex-mig-{Guid.NewGuid():N}.db");

    public void Dispose()
    {
        if (File.Exists(_tempDb))
        {
            try { File.Delete(_tempDb); } catch { /* ignore */ }
        }
    }

    [Fact]
    public void AplicarPendentes_IdempotenteERegistraVersoes()
    {
        var connStr = $"Data Source={_tempDb};Pooling=False";
        // Garante tabelas referenciadas pela migration 2
        _ = new SqliteGestaoEscritorioRepository(connStr, semearDemoPadrao: false);

        var migrator = new SqliteSchemaMigrator(connStr);
        var primeira = migrator.AplicarPendentes();
        var segunda = migrator.AplicarPendentes();

        Assert.Equal(3, primeira);
        Assert.Equal(0, segunda);

        using var conn = new SqliteConnection(connStr);
        conn.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT COUNT(1) FROM schema_migrations;";
        Assert.Equal(3L, Convert.ToInt64(cmd.ExecuteScalar()));
    }
}
