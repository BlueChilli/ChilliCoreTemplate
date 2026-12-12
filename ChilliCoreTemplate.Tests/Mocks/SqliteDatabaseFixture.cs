using ChilliCoreTemplate.Data;
using ChilliCoreTemplate.Service;
using Mapster;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using System;

namespace ChilliCoreTemplate.Tests;

/// <summary>
/// SQLite in-memory DataContext for service tests. Each call opens its own connection, so every test gets an empty
/// database with the schema created; the test disposes the connection by disposing its context.
/// <para>
/// DataContext.OnModelCreating adjusts the model when the provider is SQLite (DateTimeOffset storage, JSON container
/// columns) so the SQL Server model builds here.
/// </para>
/// </summary>
public class SqliteDatabaseFixture
{
    public DbContextOptionsBuilder<DataContext> SetupInMemoryDatabase()
    {
        var connection = new SqliteConnection("DataSource=:memory:");
        connection.Open();

        var builder = new DbContextOptionsBuilder<DataContext>();
        builder.UseSqlite(connection);

        using var context = new DataContext(builder.Options);
        context.Database.EnsureCreated();

        return builder;
    }

    private static readonly Lazy<bool> _linqMappers = new(() =>
    {
        LinqMappers.Configure((FileStoragePath)null);
        return true;
    });

    /// <summary>
    /// LinqMapper is a process-wide static registry that throws if the same map is registered
    /// twice, so configure it at most once per test run - whichever test class gets there first.
    /// </summary>
    public static void ConfigureLinqMappers() => _ = _linqMappers.Value;

    private static readonly Lazy<bool> _mapster = new(() =>
    {
        TypeAdapterConfig.GlobalSettings.Scan(typeof(BaseService).Assembly);
        return true;
    });

    /// <summary>
    /// Loads the service assembly's Mapster maps into the global config, as Program does. The config is process-wide,
    /// so scan it once per test run, before any test maps.
    /// </summary>
    public static void ConfigureMapster() => _ = _mapster.Value;
}
