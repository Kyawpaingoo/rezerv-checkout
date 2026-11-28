using Application.Abstractions;
using Infra.HealthChecks;
using Infra.Persistence;
using Infra.Persistence.Repositories;
using Infra.Redis;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using StackExchange.Redis;

namespace Infra;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("MySql")
            ?? throw new InvalidOperationException("ConnectionStrings:MySql is missing.");

        services.AddDbContext<CheckoutDbContext>(options =>
            options.UseMySql(connectionString, new MySqlServerVersion(new Version(8, 0, 36))));

        services.AddScoped<ICustomerRepository, CustomerRepository>();
        services.AddScoped<IProductRepository, ProductRepository>();

        var redisConnectionString = configuration.GetConnectionString("Redis")
            ?? throw new InvalidOperationException("ConnectionStrings:Redis is missing.");

        // One shared multiplexer for the whole app. AbortOnConnectFail = false lets the API start
        // (and keep reconnecting) while Redis is down: the MySQL unique index still guards idempotency.
        services.AddSingleton<IConnectionMultiplexer>(_ =>
        {
            var redisOptions = ConfigurationOptions.Parse(redisConnectionString);
            redisOptions.AbortOnConnectFail = false;
            return ConnectionMultiplexer.Connect(redisOptions);
        });

        services.AddSingleton<IDistributedLock, RedisDistributedLock>();
        services.AddSingleton<ICacheService, RedisCacheService>();

        // MySQL down = Unhealthy (HTTP 503): no payment can be recorded.
        // Redis down = Degraded (HTTP 200): checkout still works, the DB unique index is the guard.
        services.AddHealthChecks()
            .AddCheck<MySqlHealthCheck>("mysql", failureStatus: HealthStatus.Unhealthy)
            .AddCheck<RedisHealthCheck>("redis", failureStatus: HealthStatus.Degraded);

        return services;
    }

    public static async Task MigrateDatabaseAsync(this IServiceProvider services)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<CheckoutDbContext>();
        await db.Database.MigrateAsync();
    }
}
