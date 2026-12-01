using Application.Abstractions.IRepository;
using Application.Abstractions.IServices;
using Infra.HealthChecks;
using Infra.Payments.TwoC2P;
using Infra.Persistence;
using Infra.Persistence.Repositories;
using Infra.Redis;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;
using StackExchange.Redis;

namespace Infra;

// Registers Infra services.
public static class DependencyInjection
{
    private const int RedisCommandTimeoutMilliseconds = 1000;

    // HS256 needs a key of at least 32 bytes.
    private const int MinimumSecretKeyLength = 32;

    // Adds database, Redis, payment gateway and health checks.
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("MySql")
            ?? throw new InvalidOperationException("ConnectionStrings:MySql is missing.");

        services.AddDbContext<CheckoutDbContext>(options =>
            options.UseMySql(connectionString, new MySqlServerVersion(new Version(8, 0, 36))));

        services.AddScoped<ICustomerRepository, CustomerRepository>();
        services.AddScoped<IProductRepository, ProductRepository>();
        services.AddScoped<ICustomerCardRepository, CustomerCardRepository>();
        services.AddScoped<ITransactionRepository, TransactionRepository>();

        var redisConnectionString = configuration.GetConnectionString("Redis")
            ?? throw new InvalidOperationException("ConnectionStrings:Redis is missing.");

        // Shared Redis connection; the API still starts while Redis is down.
        services.AddSingleton<IConnectionMultiplexer>(_ =>
        {
            var redisOptions = ConfigurationOptions.Parse(redisConnectionString);
            redisOptions.AbortOnConnectFail = false;

            // Fail fast instead of hanging requests while Redis is down.
            redisOptions.BacklogPolicy = BacklogPolicy.FailFast;
            redisOptions.AsyncTimeout = RedisCommandTimeoutMilliseconds;

            return ConnectionMultiplexer.Connect(redisOptions);
        });

        services.AddSingleton<IDistributedLock, RedisDistributedLock>();
        services.AddSingleton<ICacheService, RedisCacheService>();

        // Change this line to switch payment provider.
        services.AddTwoC2PPaymentGateway(configuration);

        // MySQL down is Unhealthy; Redis down is only Degraded.
        services.AddHealthChecks()
            .AddCheck<MySqlHealthCheck>("mysql", failureStatus: HealthStatus.Unhealthy)
            .AddCheck<RedisHealthCheck>("redis", failureStatus: HealthStatus.Degraded);

        return services;
    }

    // Applies pending EF Core migrations.
    public static async Task MigrateDatabaseAsync(this IServiceProvider services)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<CheckoutDbContext>();
        await db.Database.MigrateAsync();
    }

    #region Private Methods
    // Registers the 2C2P gateway and its options.
    private static void AddTwoC2PPaymentGateway(this IServiceCollection services, IConfiguration configuration)
    {
        // Validate settings at startup.
        services.AddOptions<TwoC2POptions>()
            .Bind(configuration.GetSection(TwoC2POptions.SectionName))
            .Validate(o => Uri.IsWellFormedUriString(o.BaseUrl, UriKind.Absolute) && o.BaseUrl.EndsWith('/'),
                "TwoC2P:BaseUrl must be an absolute URL ending with '/'.")
            .Validate(o => !string.IsNullOrWhiteSpace(o.MerchantId), "TwoC2P:MerchantId is missing.")
            .Validate(o => o.SecretKey.Length >= MinimumSecretKeyLength,
                $"TwoC2P:SecretKey is missing or shorter than {MinimumSecretKeyLength} characters.")
            .Validate(o => !string.IsNullOrWhiteSpace(o.FrontendReturnUrl), "TwoC2P:FrontendReturnUrl is missing.")
            .Validate(o => !string.IsNullOrWhiteSpace(o.BackendReturnUrl), "TwoC2P:BackendReturnUrl is missing.")
            .ValidateOnStart();

        services.AddSingleton<TwoC2PJwt>();

        services.AddHttpClient<IPaymentGateway, TwoC2PPaymentGateway>((serviceProvider, client) =>
        {
            var options = serviceProvider.GetRequiredService<IOptions<TwoC2POptions>>().Value;
            client.BaseAddress = new Uri(options.BaseUrl);
            client.Timeout = TimeSpan.FromSeconds(options.TimeoutSeconds);
        });
    }
    #endregion
}
