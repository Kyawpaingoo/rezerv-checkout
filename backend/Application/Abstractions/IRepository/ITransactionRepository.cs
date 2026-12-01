using Application.Payments;
using Domain.Entities;

namespace Application.Abstractions.IRepository;

// Data access for transactions; always reads MySQL, never the cache.
public interface ITransactionRepository
{
    // Inserts a Pending transaction, or reports which unique index rejected it.
    Task<TransactionInsertResult> InsertAsync(Transaction transaction, CancellationToken cancellationToken);

    // Gets the transaction for an Idempotency-Key, or null.
    Task<Transaction?> GetByIdempotencyKeyAsync(string idempotencyKey, CancellationToken cancellationToken);

    // Gets the transaction for an invoice number, or null.
    Task<Transaction?> GetByInvoiceNoAsync(string invoiceNo, CancellationToken cancellationToken);

    // Saves the payment token and redirect URL from 2C2P.
    Task SetPaymentSessionAsync(long id, string paymentToken, string? redirectUrl, CancellationToken cancellationToken);

    // Links a saved card if none is linked yet; returns false if nothing changed.
    Task<bool> LinkCardIfUnsetAsync(long id, int customerCardId, CancellationToken ct);

    // Marks a Pending transaction Failed; returns false if it was already final.
    Task<bool> MarkFailedIfPendingAsync(long id, string respCode, string respDesc, CancellationToken cancellationToken);

    // Marks a Pending transaction Succeeded; returns false if it was already final.
    Task<bool> MarkSucceedIfPendingAsync(long id, PaymentResult result, DateTime paidAt, CancellationToken ct);
}
