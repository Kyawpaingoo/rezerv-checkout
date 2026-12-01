using Application.Abstractions.IRepository;
using Application.Payments;
using Domain.Entities;
using Domain.Enums;
using Infra.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;

namespace Tests.Persistence;

// Integration tests for TransactionRepository on real MySQL (needs Docker).
public class TransactionRepositoryTests(MySqlFixture mySql) : IClassFixture<MySqlFixture>
{
    private const int SeededCustomerId = 1;
    private const int SeededProductId = 1;

    // New key inserts the transaction.
    [Fact]
    public async Task InsertAsync_NewIdempotencyKey_InsertsTheTransaction()
    {
        var transaction = NewPendingTransaction();

        Assert.Equal(TransactionInsertResult.Inserted, await InsertAsync(transaction));

        var saved = await GetByIdempotencyKeyAsync(transaction.IdempotencyKey);
        Assert.NotNull(saved);
        Assert.Equal(transaction.InvoiceNo, saved.InvoiceNo);
        Assert.Equal(TransactionStatus.Pending, saved.Status);
        Assert.Equal(25.00m, saved.Amount);
    }

    // Same key reports a duplicate.
    [Fact]
    public async Task InsertAsync_SameIdempotencyKey_ReportsTheDuplicateAndKeepsTheOriginal()
    {
        var original = NewPendingTransaction();
        var duplicate = NewPendingTransaction(idempotencyKey: original.IdempotencyKey);
        await InsertAsync(original);

        Assert.Equal(TransactionInsertResult.DuplicateIdempotencyKey, await InsertAsync(duplicate));

        var saved = await GetByIdempotencyKeyAsync(original.IdempotencyKey);
        Assert.Equal(original.InvoiceNo, saved!.InvoiceNo);
    }

    // A rejected insert is not retried.
    [Fact]
    public async Task InsertAsync_AfterDuplicate_DoesNotRetryTheInsertOnTheNextSave()
    {
        var original = NewPendingTransaction();
        var duplicate = NewPendingTransaction(idempotencyKey: original.IdempotencyKey);
        await InsertAsync(original);

        await using var db = mySql.CreateDbContext();
        Assert.Equal(TransactionInsertResult.DuplicateIdempotencyKey,
            await new TransactionRepository(db).InsertAsync(duplicate, CancellationToken.None));

        // Would fail if the rejected row were still tracked.
        await db.SaveChangesAsync();
    }

    // Same invoice number is not a replay.
    [Fact]
    public async Task InsertAsync_SameInvoiceNo_IsNotTreatedAsAReplay()
    {
        var original = NewPendingTransaction();
        var collision = NewPendingTransaction(invoiceNo: original.InvoiceNo);
        await InsertAsync(original);

        // An invoice clash is not a replay.
        Assert.Equal(TransactionInsertResult.DuplicateInvoiceNo, await InsertAsync(collision));
        Assert.Null(await GetByIdempotencyKeyAsync(collision.IdempotencyKey));
    }

    // Finds by invoice number, or null.
    [Fact]
    public async Task GetByInvoiceNoAsync_FindsTheTransaction_AndReturnsNullForAnUnknownOne()
    {
        var transaction = NewPendingTransaction();
        await InsertAsync(transaction);

        await using var db = mySql.CreateDbContext();
        var repository = new TransactionRepository(db);

        var found = await repository.GetByInvoiceNoAsync(transaction.InvoiceNo, CancellationToken.None);
        Assert.Equal(transaction.IdempotencyKey, found!.IdempotencyKey);
        Assert.Null(await repository.GetByInvoiceNoAsync("INV-DOES-NOT-EXIST", CancellationToken.None));
    }

    // Saves token and URL, keeps Pending.
    [Fact]
    public async Task SetPaymentSessionAsync_SavesTokenAndRedirectUrl_AndLeavesStatusPending()
    {
        var transaction = NewPendingTransaction();
        await InsertAsync(transaction);

        await using (var db = mySql.CreateDbContext())
        {
            await new TransactionRepository(db).SetPaymentSessionAsync(
                transaction.Id, "payment-token", "https://sandbox-pgw.2c2p.com/pay", CancellationToken.None);
        }

        var saved = await GetByIdempotencyKeyAsync(transaction.IdempotencyKey);
        Assert.Equal("payment-token", saved!.PaymentToken);
        Assert.Equal("https://sandbox-pgw.2c2p.com/pay", saved.RedirectUrl);
        Assert.Equal(TransactionStatus.Pending, saved.Status);
    }

    // Links a card when none is linked.
    [Fact]
    public async Task LinkCardIfUnsetAsync_NoCardYet_LinksTheCard()
    {
        var transaction = NewPendingTransaction();
        await InsertAsync(transaction);
        var cardId = await AddCardAsync();

        Assert.True(await LinkCardAsync(transaction.Id, cardId));

        Assert.Equal(cardId, (await GetByIdempotencyKeyAsync(transaction.IdempotencyKey))!.CustomerCardId);
    }

    // Keeps an already linked card.
    [Fact]
    public async Task LinkCardIfUnsetAsync_CardAlreadyLinked_LeavesIt()
    {
        var chargedCardId = await AddCardAsync();
        var otherCardId = await AddCardAsync();
        var transaction = NewPendingTransaction();
        transaction.CustomerCardId = chargedCardId;
        await InsertAsync(transaction);

        Assert.False(await LinkCardAsync(transaction.Id, otherCardId));

        Assert.Equal(chargedCardId, (await GetByIdempotencyKeyAsync(transaction.IdempotencyKey))!.CustomerCardId);
    }

    // Pending transaction is marked failed.
    [Fact]
    public async Task MarkFailedIfPendingAsync_PendingTransaction_MarksItFailed()
    {
        var transaction = NewPendingTransaction();
        await InsertAsync(transaction);

        Assert.True(await MarkFailedAsync(transaction.Id, "9015", "Duplicate invoice."));

        var saved = await GetByIdempotencyKeyAsync(transaction.IdempotencyKey);
        Assert.Equal(TransactionStatus.Failed, saved!.Status);
        Assert.Equal("9015", saved.RespCode);
        Assert.Equal("Duplicate invoice.", saved.RespDesc);
    }

    // Succeeded transaction is unchanged.
    [Fact]
    public async Task MarkFailedIfPendingAsync_SucceededTransaction_LeavesItUnchanged()
    {
        var transaction = NewPendingTransaction();
        transaction.Status = TransactionStatus.Succeeded;
        transaction.RespCode = "0000";
        await InsertAsync(transaction);

        Assert.False(await MarkFailedAsync(transaction.Id, "9015", "Duplicate invoice."));

        var saved = await GetByIdempotencyKeyAsync(transaction.IdempotencyKey);
        Assert.Equal(TransactionStatus.Succeeded, saved!.Status);
        Assert.Equal("0000", saved.RespCode);
    }

    // Pending transaction saves provider details.
    [Fact]
    public async Task MarkSucceedIfPendingAsync_PendingTransaction_SavesTheProviderDetails()
    {
        var transaction = NewPendingTransaction();
        await InsertAsync(transaction);
        var paidAt = new DateTime(2026, 11, 29, 8, 0, 0, DateTimeKind.Utc);

        Assert.True(await MarkSucceededAsync(transaction, paidAt));

        var saved = await GetByIdempotencyKeyAsync(transaction.IdempotencyKey);
        Assert.Equal(TransactionStatus.Succeeded, saved!.Status);
        Assert.Equal("CC", saved.PaymentChannel);
        Assert.Equal("411111XXXXXX1111", saved.MaskedCardNo);
        Assert.Equal("tran-ref-1", saved.ProviderRef);
        Assert.Equal("0000", saved.RespCode);
        Assert.Equal(paidAt, saved.PaidAt);
    }

    // Saves values at 2C2P's max lengths.
    [Fact]
    public async Task MarkSucceedIfPendingAsync_SavesValuesAsLongAs2C2PAllows()
    {
        // Max lengths allowed by 2C2P.
        var transaction = NewPendingTransaction();
        await InsertAsync(transaction);
        var result = new PaymentResult(
            transaction.InvoiceNo, transaction.Amount, transaction.Currency, PaymentOutcome.Succeeded, "0000",
            RespDesc: new string('d', 255), PaymentChannel: new string('c', 30), "411111XXXXXX1111",
            ProviderRef: new string('r', 255), CustomerToken: null);

        await using (var db = mySql.CreateDbContext())
        {
            Assert.True(await new TransactionRepository(db).MarkSucceedIfPendingAsync(
                transaction.Id, result, DateTime.UtcNow, CancellationToken.None));
        }

        var saved = await GetByIdempotencyKeyAsync(transaction.IdempotencyKey);
        Assert.Equal(result.RespDesc, saved!.RespDesc);
        Assert.Equal(result.PaymentChannel, saved.PaymentChannel);
        Assert.Equal(result.ProviderRef, saved.ProviderRef);
    }

    // Failed transaction is unchanged.
    [Fact]
    public async Task MarkSucceedIfPendingAsync_FailedTransaction_LeavesItUnchanged()
    {
        var transaction = NewPendingTransaction();
        transaction.Status = TransactionStatus.Failed;
        transaction.RespCode = "4005";
        await InsertAsync(transaction);

        Assert.False(await MarkSucceededAsync(transaction, DateTime.UtcNow));

        var saved = await GetByIdempotencyKeyAsync(transaction.IdempotencyKey);
        Assert.Equal(TransactionStatus.Failed, saved!.Status);
        Assert.Equal("4005", saved.RespCode);
        Assert.Null(saved.PaidAt);
    }

    // Builds a new Pending transaction.
    private static Transaction NewPendingTransaction(string? idempotencyKey = null, string? invoiceNo = null)
    {
        var unique = Guid.NewGuid().ToString("N");

        return new Transaction
        {
            CustomerId = SeededCustomerId,
            ProductId = SeededProductId,
            IdempotencyKey = idempotencyKey ?? unique,
            InvoiceNo = invoiceNo ?? $"INV{unique[..20]}",
            Amount = 25.00m,
            Currency = "SGD",
            Status = TransactionStatus.Pending,
            PaymentProvider = "2C2P",
            CreatedAt = DateTime.UtcNow
        };
    }

    // Inserts with a fresh DbContext.
    private async Task<TransactionInsertResult> InsertAsync(Transaction transaction)
    {
        await using var db = mySql.CreateDbContext();
        return await new TransactionRepository(db).InsertAsync(transaction, CancellationToken.None);
    }

    // Adds a saved card and returns its id.
    private async Task<int> AddCardAsync()
    {
        var card = new CustomerCard
        {
            CustomerId = SeededCustomerId,
            CustomerToken = Guid.NewGuid().ToString("N"),
            MaskedCardNo = "411111XXXXXX1111",
            CreatedAt = DateTime.UtcNow,
        };

        await using var db = mySql.CreateDbContext();
        await new CustomerCardRepository(db).InsertAsync(card, CancellationToken.None);
        return card.Id;
    }

    // Links a card with a fresh DbContext.
    private async Task<bool> LinkCardAsync(long transactionId, int cardId)
    {
        await using var db = mySql.CreateDbContext();
        return await new TransactionRepository(db).LinkCardIfUnsetAsync(transactionId, cardId, CancellationToken.None);
    }

    // Loads by idempotency key.
    private async Task<Transaction?> GetByIdempotencyKeyAsync(string idempotencyKey)
    {
        await using var db = mySql.CreateDbContext();
        return await new TransactionRepository(db).GetByIdempotencyKeyAsync(idempotencyKey, CancellationToken.None);
    }

    // Marks succeeded with a fresh DbContext.
    private async Task<bool> MarkSucceededAsync(Transaction transaction, DateTime paidAt)
    {
        var result = new PaymentResult(
            transaction.InvoiceNo, transaction.Amount, transaction.Currency, PaymentOutcome.Succeeded, "0000",
            "Transaction is successful.", "CC", "411111XXXXXX1111", "tran-ref-1", CustomerToken: null);

        await using var db = mySql.CreateDbContext();
        return await new TransactionRepository(db).MarkSucceedIfPendingAsync(transaction.Id, result, paidAt, CancellationToken.None);
    }

    // Marks failed with a fresh DbContext.
    private async Task<bool> MarkFailedAsync(long id, string respCode, string respDesc)
    {
        await using var db = mySql.CreateDbContext();
        return await new TransactionRepository(db).MarkFailedIfPendingAsync(id, respCode, respDesc, CancellationToken.None);
    }
}
