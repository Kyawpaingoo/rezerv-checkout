using Application.Payments;
using Domain.Entities;

namespace Application.Abstractions.IRepository;

// Every read goes to MySQL: transaction status is never cached.
public interface ITransactionRepository
{
    // Inserts the Pending transaction, or reports which unique index rejected it. The idempotency key
    // index is the last guard against a second 2C2P call when the Redis lock is missing (Redis down)
    // or expired.
    Task<TransactionInsertResult> InsertAsync(Transaction transaction, CancellationToken cancellationToken);

    // Checkout replay: the original transaction for a repeated Idempotency-Key.
    Task<Transaction?> GetByIdempotencyKeyAsync(string idempotencyKey, CancellationToken cancellationToken);

    // Result page and backend notification.
    Task<Transaction?> GetByInvoiceNoAsync(string invoiceNo, CancellationToken cancellationToken);

    // Saves the Payment Token result, so a replayed checkout returns the same redirect URL. redirectUrl is
    // the hosted page or a saved card's 3-D Secure page, and null when a saved card needs no redirect.
    Task SetPaymentSessionAsync(long id, string paymentToken, string? redirectUrl, CancellationToken cancellationToken);

    // Links the transaction to the card it saved. Only when no card is linked yet, so the card that a
    // saved-card payment was charged with is never replaced. Returns false when nothing changed.
    Task<bool> LinkCardIfUnsetAsync(long id, int customerCardId, CancellationToken ct);

    // Pending → Failed. Returns false when the transaction is no longer Pending, so a final status
    // is never overwritten.
    Task<bool> MarkFailedIfPendingAsync(long id, string respCode, string respDesc, CancellationToken cancellationToken);

    // Pending → Succeeded with the provider's details. Returns false when the transaction is already
    // final, so a duplicate or late notification never changes it.
    Task<bool> MarkSucceedIfPendingAsync(long id, PaymentResult result, DateTime paidAt, CancellationToken ct);
}
