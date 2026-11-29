using Domain.Entities;
using Domain.Enums;
using Infra.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;

namespace Tests.Persistence;

// Needs Docker. Each test uses its own idempotency key and invoiceNo, so tests sharing the
// container don't affect each other. A new DbContext per step mirrors separate HTTP requests.
public class TransactionRepositoryTests(MySqlFixture mySql) : IClassFixture<MySqlFixture>
{
    private const int SeededCustomerId = 1;
    private const int SeededProductId = 1;

    [Fact]
    public async Task TryAddAsync_NewIdempotencyKey_InsertsTheTransaction()
    {
        var transaction = NewPendingTransaction();

        Assert.True(await AddAsync(transaction));

        var saved = await GetByIdempotencyKeyAsync(transaction.IdempotencyKey);
        Assert.NotNull(saved);
        Assert.Equal(transaction.InvoiceNo, saved.InvoiceNo);
        Assert.Equal(TransactionStatus.Pending, saved.Status);
        Assert.Equal(25.00m, saved.Amount);
    }

    [Fact]
    public async Task TryAddAsync_SameIdempotencyKey_ReturnsFalseAndKeepsTheOriginal()
    {
        var original = NewPendingTransaction();
        var duplicate = NewPendingTransaction(idempotencyKey: original.IdempotencyKey);
        await AddAsync(original);

        Assert.False(await AddAsync(duplicate));

        var saved = await GetByIdempotencyKeyAsync(original.IdempotencyKey);
        Assert.Equal(original.InvoiceNo, saved!.InvoiceNo);
    }

    [Fact]
    public async Task TryAddAsync_AfterDuplicate_DoesNotRetryTheInsertOnTheNextSave()
    {
        var original = NewPendingTransaction();
        var duplicate = NewPendingTransaction(idempotencyKey: original.IdempotencyKey);
        await AddAsync(original);

        await using var db = mySql.CreateDbContext();
        Assert.False(await new TransactionRepository(db).TryAddAsync(duplicate, CancellationToken.None));

        // Would throw a duplicate-key error again if the rejected row were still tracked.
        await db.SaveChangesAsync();
    }

    [Fact]
    public async Task TryAddAsync_SameInvoiceNo_IsNotTreatedAsAReplay()
    {
        var original = NewPendingTransaction();
        var collision = NewPendingTransaction(invoiceNo: original.InvoiceNo);
        await AddAsync(original);

        // A different checkout that drew the same invoiceNo must not be answered with someone else's payment.
        await Assert.ThrowsAsync<DbUpdateException>(() => AddAsync(collision));
    }

    [Fact]
    public async Task GetByInvoiceNoAsync_FindsTheTransaction_AndReturnsNullForAnUnknownOne()
    {
        var transaction = NewPendingTransaction();
        await AddAsync(transaction);

        await using var db = mySql.CreateDbContext();
        var repository = new TransactionRepository(db);

        var found = await repository.GetByInvoiceNoAsync(transaction.InvoiceNo, CancellationToken.None);
        Assert.Equal(transaction.IdempotencyKey, found!.IdempotencyKey);
        Assert.Null(await repository.GetByInvoiceNoAsync("INV-DOES-NOT-EXIST", CancellationToken.None));
    }

    [Fact]
    public async Task SetPaymentSessionAsync_SavesTokenAndRedirectUrl_AndLeavesStatusPending()
    {
        var transaction = NewPendingTransaction();
        await AddAsync(transaction);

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

    [Fact]
    public async Task MarkFailedIfPendingAsync_PendingTransaction_MarksItFailed()
    {
        var transaction = NewPendingTransaction();
        await AddAsync(transaction);

        Assert.True(await MarkFailedAsync(transaction.Id, "9015", "Duplicate invoice."));

        var saved = await GetByIdempotencyKeyAsync(transaction.IdempotencyKey);
        Assert.Equal(TransactionStatus.Failed, saved!.Status);
        Assert.Equal("9015", saved.RespCode);
        Assert.Equal("Duplicate invoice.", saved.RespDesc);
    }

    [Fact]
    public async Task MarkFailedIfPendingAsync_SucceededTransaction_LeavesItUnchanged()
    {
        var transaction = NewPendingTransaction();
        transaction.Status = TransactionStatus.Succeeded;
        transaction.RespCode = "0000";
        await AddAsync(transaction);

        Assert.False(await MarkFailedAsync(transaction.Id, "9015", "Duplicate invoice."));

        var saved = await GetByIdempotencyKeyAsync(transaction.IdempotencyKey);
        Assert.Equal(TransactionStatus.Succeeded, saved!.Status);
        Assert.Equal("0000", saved.RespCode);
    }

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

    private async Task<bool> AddAsync(Transaction transaction)
    {
        await using var db = mySql.CreateDbContext();
        return await new TransactionRepository(db).TryAddAsync(transaction, CancellationToken.None);
    }

    private async Task<Transaction?> GetByIdempotencyKeyAsync(string idempotencyKey)
    {
        await using var db = mySql.CreateDbContext();
        return await new TransactionRepository(db).GetByIdempotencyKeyAsync(idempotencyKey, CancellationToken.None);
    }

    private async Task<bool> MarkFailedAsync(long id, string respCode, string respDesc)
    {
        await using var db = mySql.CreateDbContext();
        return await new TransactionRepository(db).MarkFailedIfPendingAsync(id, respCode, respDesc, CancellationToken.None);
    }
}
