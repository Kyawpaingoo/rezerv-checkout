using Domain.Entities;

namespace Application.Abstractions;

// Every read goes to MySQL: transaction status is never cached.
public interface ITransactionRepository
{
    // Inserts the Pending transaction. Returns false when a transaction with the same idempotency key
    // already exists. This is the last guard against a second 2C2P call when the Redis lock is
    // missing (Redis down) or expired.
    Task<bool> TryAddAsync(Transaction transaction, CancellationToken cancellationToken);

    // Checkout replay: the original transaction for a repeated Idempotency-Key.
    Task<Transaction?> GetByIdempotencyKeyAsync(string idempotencyKey, CancellationToken cancellationToken);

    // Result page and backend notification.
    Task<Transaction?> GetByInvoiceNoAsync(string invoiceNo, CancellationToken cancellationToken);

    // Saves the Payment Token result, so a replayed checkout returns the same redirect URL.
    Task SetPaymentSessionAsync(long id, string paymentToken, string redirectUrl, CancellationToken cancellationToken);

    // Pending → Failed. Returns false when the transaction is no longer Pending, so a final status
    // is never overwritten.
    Task<bool> MarkFailedIfPendingAsync(long id, string respCode, string respDesc, CancellationToken cancellationToken);
}
