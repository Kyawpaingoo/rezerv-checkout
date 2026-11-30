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

// Real MySQL 8 and Redis containers, started once for the test class. Each test builds its own API
// host, usually with its own fake 2C2P, so call counts never leak between tests.
public sealed class CheckoutApiFixture : IAsyncLifetime
{
    // Fake values that only pass the startup validation of TwoC2POptions; 2C2P itself is replaced.
    private const string TestMerchantId = "TEST_MERCHANT";
    private const string TestSecretKey = "test-secret-key-that-is-at-least-32-chars";
    private const string TestBackendReturnUrl = "https://checkout.test/api/payments/2c2p/notification";

    // Not "Development", so appsettings.Development.json (real sandbox credentials) is never loaded.
    private const string TestEnvironment = "Testing";

    private readonly MySqlContainer mySql = new MySqlBuilder("mysql:8.0").Build();
    private readonly RedisContainer redis = new RedisBuilder("redis:7.4").Build();

    // Signs a payload the way 2C2P does, with the same fake secret the API host is given.
    private readonly TwoC2PJwt jwt = new(Options.Create(new TwoC2POptions { SecretKey = TestSecretKey }));

    public string SignAs2C2P(object payload) => jwt.Sign(payload);

    // paymentGateway null keeps the real 2C2P gateway, so its signature checks run (notification tests).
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

    public CheckoutDbContext CreateDbContext()
    {
        var options = new DbContextOptionsBuilder<CheckoutDbContext>()
            .UseMySql(mySql.GetConnectionString(), new MySqlServerVersion(new Version(8, 0, 36)))
            .Options;

        return new CheckoutDbContext(options);
    }

    public async Task InitializeAsync()
    {
        await Task.WhenAll(mySql.StartAsync(), redis.StartAsync());
    }

    public async Task DisposeAsync()
    {
        await mySql.DisposeAsync();
        await redis.DisposeAsync();
    }
}
