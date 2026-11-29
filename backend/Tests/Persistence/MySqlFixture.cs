using Infra.Persistence;
using Microsoft.EntityFrameworkCore;
using Testcontainers.MySql;

namespace Tests.Persistence;

// One real MySQL 8 container per test class, with the app's migrations (and seed data) applied.
// Real MySQL rather than an in-memory provider: the tests depend on unique indexes, duplicate-key
// errors and conditional UPDATEs behaving exactly as in production.
public sealed class MySqlFixture : IAsyncLifetime
{
    private readonly MySqlContainer container = new MySqlBuilder("mysql:8.0").Build();

    public CheckoutDbContext CreateDbContext()
    {
        var options = new DbContextOptionsBuilder<CheckoutDbContext>()
            .UseMySql(container.GetConnectionString(), new MySqlServerVersion(new Version(8, 0, 36)))
            .Options;

        return new CheckoutDbContext(options);
    }

    public async Task InitializeAsync()
    {
        await container.StartAsync();

        await using var db = CreateDbContext();
        await db.Database.MigrateAsync();
    }

    public async Task DisposeAsync() => await container.DisposeAsync();
}
