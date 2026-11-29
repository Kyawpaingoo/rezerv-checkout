using Domain.Entities;
using Infra.Persistence.Repositories;

namespace Tests.Persistence;

// Needs Docker. Each test uses its own customer token, so tests sharing the container don't collide.
public class CustomerCardRepositoryTests(MySqlFixture mySql) : IClassFixture<MySqlFixture>
{
    private const int SeededCustomerId = 1;
    private const int OtherSeededCustomerId = 2;

    [Fact]
    public async Task AddAsync_NewToken_SavesTheCard()
    {
        var token = NewToken();

        Assert.True(await AddAsync(NewCard(SeededCustomerId, token)));

        var cards = await GetCardsAsync(SeededCustomerId);
        Assert.Contains(cards, c => c.CustomerToken == token);
    }

    [Fact]
    public async Task AddAsync_SameTokenTwice_ReturnsFalseAndKeepsOneCard()
    {
        var token = NewToken();
        await AddAsync(NewCard(SeededCustomerId, token));

        Assert.False(await AddAsync(NewCard(SeededCustomerId, token)));

        var cards = await GetCardsAsync(SeededCustomerId);
        Assert.Single(cards, c => c.CustomerToken == token);
    }

    [Fact]
    public async Task AddAsync_InParallel_SavesTheCardOnce()
    {
        var token = NewToken();

        var results = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => AddAsync(NewCard(SeededCustomerId, token))));

        Assert.Single(results, added => added);
        Assert.Single(await GetCardsAsync(SeededCustomerId), c => c.CustomerToken == token);
    }

    [Fact]
    public async Task AddAsync_SameTokenForAnotherCustomer_IsAllowed()
    {
        // The unique index is (customer_id, customer_token), not the token alone.
        var token = NewToken();
        await AddAsync(NewCard(SeededCustomerId, token));

        Assert.True(await AddAsync(NewCard(OtherSeededCustomerId, token)));
    }

    [Fact]
    public async Task GetIdByTokenAsync_FindsOnlyThatCustomersCard()
    {
        var token = NewToken();
        var card = NewCard(SeededCustomerId, token);
        await AddAsync(card);

        await using var db = mySql.CreateDbContext();
        var repository = new CustomerCardRepository(db);

        Assert.Equal(card.Id, await repository.GetIdByTokenAsync(SeededCustomerId, token, CancellationToken.None));
        Assert.Null(await repository.GetIdByTokenAsync(OtherSeededCustomerId, token, CancellationToken.None));
        Assert.Null(await repository.GetIdByTokenAsync(SeededCustomerId, NewToken(), CancellationToken.None));
    }

    private async Task<bool> AddAsync(CustomerCard card)
    {
        await using var db = mySql.CreateDbContext();
        return await new CustomerCardRepository(db).AddAsync(card, CancellationToken.None);
    }

    private async Task<IReadOnlyList<CustomerCard>> GetCardsAsync(int customerId)
    {
        await using var db = mySql.CreateDbContext();
        return await new CustomerCardRepository(db).GetByCustomerIdAsync(customerId, CancellationToken.None);
    }

    private static CustomerCard NewCard(int customerId, string token) => new()
    {
        CustomerId = customerId,
        CustomerToken = token,
        MaskedCardNo = "411111XXXXXX1111",
        CreatedAt = DateTime.UtcNow,
    };

    private static string NewToken() => Guid.NewGuid().ToString("N");
}
