using Application.Abstractions.IServices;
using Infra.Payments.TwoC2P;
using Infra.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Testcontainers.MySql;
using Testcontainers.Redis;

namespace Tests.Checkout;

// Starts MySQL and Redis containers and builds test API hosts.
public sealed class CheckoutApiFixture : IAsyncLifetime
{
    // Fake 2C2P settings that pass startup validation.
    private const string TestMerchantId = "TEST_MERCHANT";
    private const string TestSecretKey = "test-secret-key-that-is-at-least-32-chars";
    private const string TestBackendReturnUrl = "https://checkout.test/api/payments/2c2p/notification";

    // Avoids loading appsettings.Development.json.
    private const string TestEnvironment = "Testing";

    private readonly MySqlContainer mySql = new MySqlBuilder("mysql:8.0").Build();
    private readonly RedisContainer redis = new RedisBuilder("redis:7.4").Build();

    // Signs payloads like 2C2P with the test secret.
    private readonly TwoC2PJwt jwt = new(Options.Create(new TwoC2POptions { SecretKey = TestSecretKey }));

    // Returns a JWT signed like 2C2P would sign it.
    public string SignAs2C2P(object payload) => jwt.Sign(payload);

    // Builds an API host; a null gateway keeps the real 2C2P gateway.
    public WebApplicationFactory<Program> CreateApi(IPaymentGateway? paymentGateway, IDistributedLock? distributedLock = null)
    {
        return new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment(TestEnvironment);
            builder.UseSetting("ConnectionStrings:MySql", mySql.GetConnectionString());
            builder.UseSetting("ConnectionStrings:Redis", redis.GetConnectionString());
            builder.UseSetting("TwoC2P:MerchantId", TestMerchantId);
            builder.UseSetting("TwoC2P:SecretKey", TestSecretKey);
            builder.UseSetting("TwoC2P:BackendReturnUrl", TestBackendReturnUrl);

            builder.ConfigureTestServices(services =>
            {
                if (paymentGateway is not null)
                {
                    services.RemoveAll<IPaymentGateway>();
                    services.AddSingleton(paymentGateway);
                }

                if (distributedLock is not null)
                {
                    services.RemoveAll<IDistributedLock>();
                    services.AddSingleton(distributedLock);
                }
            });
        });
    }

    // Creates a DbContext for the test database.
    public CheckoutDbContext CreateDbContext()
    {
        var options = new DbContextOptionsBuilder<CheckoutDbContext>()
            .UseMySql(mySql.GetConnectionString(), new MySqlServerVersion(new Version(8, 0, 36)))
            .Options;

        return new CheckoutDbContext(options);
    }

    // Starts the containers.
    public async Task InitializeAsync()
    {
        await Task.WhenAll(mySql.StartAsync(), redis.StartAsync());
    }

    // Stops the containers.
    public async Task DisposeAsync()
    {
        await mySql.DisposeAsync();
        await redis.DisposeAsync();
    }
}
