using Infra.Persistence;
using Microsoft.EntityFrameworkCore;
using Testcontainers.MySql;

namespace Tests.Persistence;

// Real MySQL container with migrations applied, shared per test class.
public sealed class MySqlFixture : IAsyncLifetime
{
    private readonly MySqlContainer container = new MySqlBuilder("mysql:8.0").Build();

    // Creates a DbContext for the container.
    public CheckoutDbContext CreateDbContext()
    {
        var options = new DbContextOptionsBuilder<CheckoutDbContext>()
            .UseMySql(container.GetConnectionString(), new MySqlServerVersion(new Version(8, 0, 36)))
            .Options;

        return new CheckoutDbContext(options);
    }

    // Starts the container and applies migrations.
    public async Task InitializeAsync()
    {
        await container.StartAsync();

        await using var db = CreateDbContext();
        await db.Database.MigrateAsync();
    }

    // Stops the container.
    public async Task DisposeAsync() => await container.DisposeAsync();
}
