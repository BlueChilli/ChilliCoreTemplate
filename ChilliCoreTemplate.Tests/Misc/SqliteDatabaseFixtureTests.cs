using ChilliCoreTemplate.Data;
using ChilliCoreTemplate.Data.EmailAccount;
using ChilliCoreTemplate.Models;
using System;
using System.Linq;
using Xunit;

namespace ChilliCoreTemplate.Tests;

/// <summary>
/// Pins that the SQL Server model builds on SQLite, so service tests can run against SqliteDatabaseFixture.
/// </summary>
public class SqliteDatabaseFixtureTests
{
    private readonly SqliteDatabaseFixture _fixture = new();

    [Fact]
    public void SchemaIsCreatedAndAUserRoundTrips()
    {
        var options = _fixture.SetupInMemoryDatabase().Options;
        using (var context = new DataContext(options))
        {
            context.Users.Add(new User
            {
                Guid = Guid.NewGuid(),
                Email = "test@example.com",
                FirstName = "Maximiliana",
                LastName = "Featherstonehaugh-Cholmondeley",
                Status = UserStatus.Activated,
                CreatedDate = DateTime.UtcNow,
                UpdatedDate = DateTime.UtcNow
            });
            context.SaveChanges();
        }

        using (var context = new DataContext(options))
        {
            var user = context.Users.Single();
            Assert.Equal("Maximiliana Featherstonehaugh-Cholmondeley", user.FullName);
            Assert.Equal(DateTimeKind.Utc, user.CreatedDate.Kind);
        }
    }

    [Fact]
    public void LinqMappersConfigureWithoutAServiceProvider()
    {
        SqliteDatabaseFixture.ConfigureLinqMappers();
    }
}
