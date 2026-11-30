using System.Collections.Concurrent;
using Application.Abstractions.IRepository;
using Application.Abstractions.IServices;
using Application.Payments;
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

internal sealed class InMemoryCustomerCardRepository(params CustomerCard[] initialCards) : ICustomerCardRepository
{
    private readonly List<CustomerCard> cards = [.. initialCards];

    public IReadOnlyList<CustomerCard> All => cards;

    // Mirrors the unique (customer_id, customer_token) index.
    public Task<bool> InsertAsync(CustomerCard card, CancellationToken ct)
    {
        if (cards.Any(c => c.CustomerId == card.CustomerId && c.CustomerToken == card.CustomerToken))
        {
            return Task.FromResult(false);
        }

        card.Id = cards.Count + 1;
        cards.Add(card);
        return Task.FromResult(true);
    }

    public Task<int?> GetIdByTokenAsync(int customerId, string customerToken, CancellationToken ct) =>
        Task.FromResult(cards
            .Where(c => c.CustomerId == customerId && c.CustomerToken == customerToken)
            .Select(c => (int?)c.Id)
            .SingleOrDefault());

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

    // How many inserts in a row should fail as if their invoiceNo were already taken.
    public int InvoiceNoCollisionsToSimulate { get; set; }

    public List<string> RejectedInvoiceNos { get; } = [];

    // Mirrors the unique indexes on idempotency_key and invoice_no.
    public Task<TransactionInsertResult> InsertAsync(Transaction transaction, CancellationToken cancellationToken)
    {
        if (transactions.Any(t => t.IdempotencyKey == transaction.IdempotencyKey))
        {
            return Task.FromResult(TransactionInsertResult.DuplicateIdempotencyKey);
        }

        if (InvoiceNoCollisionsToSimulate > 0 || transactions.Any(t => t.InvoiceNo == transaction.InvoiceNo))
        {
            InvoiceNoCollisionsToSimulate--;
            RejectedInvoiceNos.Add(transaction.InvoiceNo);
            return Task.FromResult(TransactionInsertResult.DuplicateInvoiceNo);
        }

        Seed(transaction);
        return Task.FromResult(TransactionInsertResult.Inserted);
    }

    public Task<Transaction?> GetByIdempotencyKeyAsync(string idempotencyKey, CancellationToken cancellationToken) =>
        Task.FromResult(transactions.SingleOrDefault(t => t.IdempotencyKey == idempotencyKey));

    public Task<Transaction?> GetByInvoiceNoAsync(string invoiceNo, CancellationToken cancellationToken) =>
        Task.FromResult(transactions.SingleOrDefault(t => t.InvoiceNo == invoiceNo));

    public Task SetPaymentSessionAsync(long id, string paymentToken, string? redirectUrl, CancellationToken cancellationToken)
    {
        var transaction = transactions.Single(t => t.Id == id);
        transaction.PaymentToken = paymentToken;
        transaction.RedirectUrl = redirectUrl;
        return Task.CompletedTask;
    }

    public Task<bool> LinkCardIfUnsetAsync(long id, int customerCardId, CancellationToken ct)
    {
        var transaction = transactions.Single(t => t.Id == id);
        if (transaction.CustomerCardId is not null)
        {
            return Task.FromResult(false);
        }

        transaction.CustomerCardId = customerCardId;
        return Task.FromResult(true);
    }

    public Task<bool> MarkSucceedIfPendingAsync(long id, PaymentResult result, DateTime paidAt, CancellationToken ct)
    {
        var transaction = transactions.Single(t => t.Id == id);
        if (transaction.Status != TransactionStatus.Pending)
        {
            return Task.FromResult(false);
        }

        transaction.Status = TransactionStatus.Succeeded;
        transaction.PaymentChannel = result.PaymentChannel;
        transaction.MaskedCardNo = result.MaskedCardNo;
        transaction.ProviderRef = result.ProviderRef;
        transaction.RespCode = result.RespCode;
        transaction.RespDesc = result.RespDesc;
        transaction.PaidAt = paidAt;
        return Task.FromResult(true);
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

// Records removed keys so tests can check the saved-cards cache is invalidated.
internal sealed class FakeCacheService : ICacheService
{
    public List<string> RemovedKeys { get; } = [];

    public Task<T?> GetAsync<T>(string key, CancellationToken cancellationToken) where T : class =>
        Task.FromResult<T?>(null);

    public Task SetAsync<T>(string key, T value, TimeSpan ttl, CancellationToken cancellationToken) where T : class =>
        Task.CompletedTask;

    public Task RemoveAsync(string key, CancellationToken ct)
    {
        RemovedKeys.Add(key);
        return Task.CompletedTask;
    }
}

// Grants every lock unless told another request holds it. Also used by CheckoutApiTests to
// simulate Redis being down (no real lock), which is why the recorded keys are thread-safe.
internal sealed class FakeDistributedLock : IDistributedLock
{
    public bool IsHeldByAnotherRequest { get; set; }

    public ConcurrentQueue<string> AcquiredKeys { get; } = new();

    public Task<IAsyncDisposable?> AcquireAsync(string key, TimeSpan ttl, CancellationToken cancellationToken)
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
