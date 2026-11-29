using System.Collections.Concurrent;
using Application.Abstractions;
using Domain.Entities;
using Domain.Enums;

namespace Tests.Checkout;

// In-memory stand-ins for the repositories and the Redis lock, so CheckoutService can be unit-tested
// without Docker. The real MySQL behaviour (unique index, conditional UPDATE) is covered by
// TransactionRepositoryTests and CheckoutApiTests.

internal sealed class InMemoryCustomerRepository(params Customer[] customers) : ICustomerRepository
{
    public Task<IReadOnlyList<Customer>> GetAllAsync(CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<Customer>>(customers);

    public Task<Customer?> GetByIdAsync(int id, CancellationToken cancellationToken) =>
        Task.FromResult(customers.SingleOrDefault(c => c.Id == id));
}

internal sealed class InMemoryProductRepository(params Product[] products) : IProductRepository
{
    public Task<IReadOnlyList<Product>> GetAllAsync(CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<Product>>(products);

    public Task<Product?> GetByIdAsync(int id, CancellationToken cancellationToken) =>
        Task.FromResult(products.SingleOrDefault(p => p.Id == id));
}

internal sealed class InMemoryCustomerCardRepository(params CustomerCard[] cards) : ICustomerCardRepository
{
    public Task<IReadOnlyList<CustomerCard>> GetByCustomerIdAsync(int customerId, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<CustomerCard>>(cards.Where(c => c.CustomerId == customerId).ToList());

    public Task<CustomerCard?> GetForCustomerAsync(int cardId, int customerId, CancellationToken cancellationToken) =>
        Task.FromResult(cards.SingleOrDefault(c => c.Id == cardId && c.CustomerId == customerId));
}

internal sealed class InMemoryTransactionRepository : ITransactionRepository
{
    private readonly List<Transaction> transactions = [];
    private long nextId = 1;

    public IReadOnlyList<Transaction> All => transactions;

    // Puts a row in place as if an earlier request had created it.
    public void Seed(Transaction transaction)
    {
        transaction.Id = nextId++;
        transactions.Add(transaction);
    }

    public Task<bool> TryAddAsync(Transaction transaction, CancellationToken cancellationToken)
    {
        if (transactions.Any(t => t.IdempotencyKey == transaction.IdempotencyKey))
        {
            return Task.FromResult(false);
        }

        Seed(transaction);
        return Task.FromResult(true);
    }

    public Task<Transaction?> GetByIdempotencyKeyAsync(string idempotencyKey, CancellationToken cancellationToken) =>
        Task.FromResult(transactions.SingleOrDefault(t => t.IdempotencyKey == idempotencyKey));

    public Task<Transaction?> GetByInvoiceNoAsync(string invoiceNo, CancellationToken cancellationToken) =>
        Task.FromResult(transactions.SingleOrDefault(t => t.InvoiceNo == invoiceNo));

    public Task SetPaymentSessionAsync(long id, string paymentToken, string redirectUrl, CancellationToken cancellationToken)
    {
        var transaction = transactions.Single(t => t.Id == id);
        transaction.PaymentToken = paymentToken;
        transaction.RedirectUrl = redirectUrl;
        return Task.CompletedTask;
    }

    public Task<bool> MarkFailedIfPendingAsync(long id, string respCode, string respDesc, CancellationToken cancellationToken)
    {
        var transaction = transactions.Single(t => t.Id == id);
        if (transaction.Status != TransactionStatus.Pending)
        {
            return Task.FromResult(false);
        }

        transaction.Status = TransactionStatus.Failed;
        transaction.RespCode = respCode;
        transaction.RespDesc = respDesc;
        return Task.FromResult(true);
    }
}

// Grants every lock unless told another request holds it. Also used by CheckoutApiTests to
// simulate Redis being down (no real lock), which is why the recorded keys are thread-safe.
internal sealed class FakeDistributedLock : IDistributedLock
{
    public bool IsHeldByAnotherRequest { get; set; }

    public ConcurrentQueue<string> AcquiredKeys { get; } = new();

    public Task<IAsyncDisposable?> TryAcquireAsync(string key, TimeSpan ttl, CancellationToken cancellationToken)
    {
        if (IsHeldByAnotherRequest)
        {
            return Task.FromResult<IAsyncDisposable?>(null);
        }

        AcquiredKeys.Enqueue(key);
        return Task.FromResult<IAsyncDisposable?>(new NoOpLockHandle());
    }

    private sealed class NoOpLockHandle : IAsyncDisposable
    {
        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
