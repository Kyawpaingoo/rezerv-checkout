using System.Collections.Concurrent;
using Application.Abstractions.IRepository;
using Application.Abstractions.IServices;
using Application.Payments;
using Domain.Entities;
using Domain.Enums;

namespace Tests.Checkout;

// In-memory fakes for repositories, cache and lock used in unit tests.

// In-memory customer repository.
internal sealed class InMemoryCustomerRepository(params Customer[] customers) : ICustomerRepository
{
    // Lists all customers.
    public Task<IReadOnlyList<Customer>> GetAllAsync(CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<Customer>>(customers);

    // Gets a customer by id.
    public Task<Customer?> GetByIdAsync(int id, CancellationToken cancellationToken) =>
        Task.FromResult(customers.SingleOrDefault(c => c.Id == id));
}

// In-memory product repository.
internal sealed class InMemoryProductRepository(params Product[] products) : IProductRepository
{
    // Lists all products.
    public Task<IReadOnlyList<Product>> GetAllAsync(CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<Product>>(products);

    // Gets a product by id.
    public Task<Product?> GetByIdAsync(int id, CancellationToken cancellationToken) =>
        Task.FromResult(products.SingleOrDefault(p => p.Id == id));
}

// In-memory saved card repository.
internal sealed class InMemoryCustomerCardRepository(params CustomerCard[] initialCards) : ICustomerCardRepository
{
    private readonly List<CustomerCard> cards = [.. initialCards];

    public IReadOnlyList<CustomerCard> All => cards;

    // Adds a card unless the customer already has its token.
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

    // Finds a card id by token.
    public Task<int?> GetIdByTokenAsync(int customerId, string customerToken, CancellationToken ct) =>
        Task.FromResult(cards
            .Where(c => c.CustomerId == customerId && c.CustomerToken == customerToken)
            .Select(c => (int?)c.Id)
            .SingleOrDefault());

    // Lists a customer's cards.
    public Task<IReadOnlyList<CustomerCard>> GetByCustomerIdAsync(int customerId, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<CustomerCard>>(cards.Where(c => c.CustomerId == customerId).ToList());

    // Gets a card owned by the customer.
    public Task<CustomerCard?> GetForCustomerAsync(int cardId, int customerId, CancellationToken cancellationToken) =>
        Task.FromResult(cards.SingleOrDefault(c => c.Id == cardId && c.CustomerId == customerId));
}

// In-memory transaction repository.
internal sealed class InMemoryTransactionRepository : ITransactionRepository
{
    private readonly List<Transaction> transactions = [];
    private long nextId = 1;

    public IReadOnlyList<Transaction> All => transactions;

    // Adds an existing transaction.
    public void Seed(Transaction transaction)
    {
        transaction.Id = nextId++;
        transactions.Add(transaction);
    }

    // Number of inserts to reject as invoice clashes.
    public int InvoiceNoCollisionsToSimulate { get; set; }

    public List<string> RejectedInvoiceNos { get; } = [];

    // Inserts a transaction, mimicking the unique indexes.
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

    // Finds a transaction by idempotency key.
    public Task<Transaction?> GetByIdempotencyKeyAsync(string idempotencyKey, CancellationToken cancellationToken) =>
        Task.FromResult(transactions.SingleOrDefault(t => t.IdempotencyKey == idempotencyKey));

    // Finds a transaction by invoice number.
    public Task<Transaction?> GetByInvoiceNoAsync(string invoiceNo, CancellationToken cancellationToken) =>
        Task.FromResult(transactions.SingleOrDefault(t => t.InvoiceNo == invoiceNo));

    // Saves the payment token and redirect URL.
    public Task SetPaymentSessionAsync(long id, string paymentToken, string? redirectUrl, CancellationToken cancellationToken)
    {
        var transaction = transactions.Single(t => t.Id == id);
        transaction.PaymentToken = paymentToken;
        transaction.RedirectUrl = redirectUrl;
        return Task.CompletedTask;
    }

    // Links a card if none is linked.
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

    // Marks a Pending transaction Succeeded.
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

    // Marks a Pending transaction Failed.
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

// Cache fake that always misses and records removed keys.
internal sealed class FakeCacheService : ICacheService
{
    public List<string> RemovedKeys { get; } = [];

    // Always a cache miss.
    public Task<T?> GetAsync<T>(string key, CancellationToken cancellationToken) where T : class =>
        Task.FromResult<T?>(null);

    // Does nothing.
    public Task SetAsync<T>(string key, T value, TimeSpan ttl, CancellationToken cancellationToken) where T : class =>
        Task.CompletedTask;

    // Records the removed key.
    public Task RemoveAsync(string key, CancellationToken ct)
    {
        RemovedKeys.Add(key);
        return Task.CompletedTask;
    }
}

// Lock fake that grants every lock unless told it is held.
internal sealed class FakeDistributedLock : IDistributedLock
{
    public bool IsHeldByAnotherRequest { get; set; }

    public ConcurrentQueue<string> AcquiredKeys { get; } = new();

    // Grants the lock unless it is marked as held.
    public Task<IAsyncDisposable?> AcquireAsync(string key, TimeSpan ttl, CancellationToken cancellationToken)
    {
        if (IsHeldByAnotherRequest)
        {
            return Task.FromResult<IAsyncDisposable?>(null);
        }

        AcquiredKeys.Enqueue(key);
        return Task.FromResult<IAsyncDisposable?>(new NoOpLockHandle());
    }

    // Lock handle that does nothing.
    private sealed class NoOpLockHandle : IAsyncDisposable
    {
        // Nothing to release.
        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
