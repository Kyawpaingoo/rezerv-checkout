using Domain.Entities;
using Infra.Persistence.Repositories;

namespace Tests.Persistence;

// Integration tests for CustomerCardRepository on real MySQL (needs Docker).
public class CustomerCardRepositoryTests(MySqlFixture mySql) : IClassFixture<MySqlFixture>
{
    private const int SeededCustomerId = 1;
    private const int OtherSeededCustomerId = 2;

    // New token saves the card.
    [Fact]
    public async Task InsertAsync_NewToken_SavesTheCard()
    {
        var token = NewToken();

        Assert.True(await InsertAsync(NewCard(SeededCustomerId, token)));

        var cards = await GetCardsAsync(SeededCustomerId);
        Assert.Contains(cards, c => c.CustomerToken == token);
    }

    // Same token twice keeps one card.
    [Fact]
    public async Task InsertAsync_SameTokenTwice_ReturnsFalseAndKeepsOneCard()
    {
        var token = NewToken();
        await InsertAsync(NewCard(SeededCustomerId, token));

        Assert.False(await InsertAsync(NewCard(SeededCustomerId, token)));

        var cards = await GetCardsAsync(SeededCustomerId);
        Assert.Single(cards, c => c.CustomerToken == token);
    }

    // Parallel inserts save the card once.
    [Fact]
    public async Task InsertAsync_InParallel_SavesTheCardOnce()
    {
        var token = NewToken();

        var results = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => InsertAsync(NewCard(SeededCustomerId, token))));

        Assert.Single(results, added => added);
        Assert.Single(await GetCardsAsync(SeededCustomerId), c => c.CustomerToken == token);
    }

    // Same token is allowed for another customer.
    [Fact]
    public async Task InsertAsync_SameTokenForAnotherCustomer_IsAllowed()
    {
        // Unique per customer, not per token.
        var token = NewToken();
        await InsertAsync(NewCard(SeededCustomerId, token));

        Assert.True(await InsertAsync(NewCard(OtherSeededCustomerId, token)));
    }

    // Finds only the given customer's card.
    [Fact]
    public async Task GetIdByTokenAsync_FindsOnlyThatCustomersCard()
    {
        var token = NewToken();
        var card = NewCard(SeededCustomerId, token);
        await InsertAsync(card);

        await using var db = mySql.CreateDbContext();
        var repository = new CustomerCardRepository(db);

        Assert.Equal(card.Id, await repository.GetIdByTokenAsync(SeededCustomerId, token, CancellationToken.None));
        Assert.Null(await repository.GetIdByTokenAsync(OtherSeededCustomerId, token, CancellationToken.None));
        Assert.Null(await repository.GetIdByTokenAsync(SeededCustomerId, NewToken(), CancellationToken.None));
    }

    // Inserts a card with a fresh DbContext.
    private async Task<bool> InsertAsync(CustomerCard card)
    {
        await using var db = mySql.CreateDbContext();
        return await new CustomerCardRepository(db).InsertAsync(card, CancellationToken.None);
    }

    // Lists a customer's cards.
    private async Task<IReadOnlyList<CustomerCard>> GetCardsAsync(int customerId)
    {
        await using var db = mySql.CreateDbContext();
        return await new CustomerCardRepository(db).GetByCustomerIdAsync(customerId, CancellationToken.None);
    }

    // Builds a new card.
    private static CustomerCard NewCard(int customerId, string token) => new()
    {
        CustomerId = customerId,
        CustomerToken = token,
        MaskedCardNo = "411111XXXXXX1111",
        CreatedAt = DateTime.UtcNow,
    };

    // Creates a unique token.
    private static string NewToken() => Guid.NewGuid().ToString("N");
}
