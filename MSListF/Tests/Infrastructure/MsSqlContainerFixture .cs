using Microsoft.EntityFrameworkCore;
using MSListF.DBContext;
using Testcontainers.MsSql;

namespace MSListF.Tests.Infrastructure;

// Shared across all tests in the collection — container starts once, reused for all
public class MsSqlContainerFixture : IAsyncLifetime
{
    private readonly MsSqlContainer _container = new MsSqlBuilder()
        .WithImage("mcr.microsoft.com/mssql/server:2022-latest")
        .WithPassword("YourStrong@Passw0rd")
        .Build();

    public string ConnectionString => _container.GetConnectionString();

    public async Task InitializeAsync()
    {
        await _container.StartAsync();

        var options = BuildOptions();
        await using var ctx = new MSListContext(options);
        await ctx.Database.EnsureCreatedAsync(); // ← thay MigrateAsync bằng cái này
    }

    public async Task DisposeAsync() => await _container.DisposeAsync();

    public MSListContext CreateContext() => new(BuildOptions());

    private DbContextOptionsBuilder<MSListContext> BuildOptionsBuilder() =>
        new DbContextOptionsBuilder<MSListContext>()
            .UseSqlServer(ConnectionString);

    private DbContextOptions<MSListContext> BuildOptions() =>
        BuildOptionsBuilder().Options;
}

[CollectionDefinition(Collections.MsSql)]
public class MsSqlCollection : ICollectionFixture<MsSqlContainerFixture> { }

public static class Collections
{
    public const string MsSql = "MsSql";
}