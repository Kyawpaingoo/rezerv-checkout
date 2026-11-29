using Application.Abstractions;
using Domain.Entities;
using Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace Infra.Persistence.Repositories;

internal sealed class TransactionRepository(CheckoutDbContext db) : ITransactionRepository
{
    private const string IdempotencyKeyIndex = "ux_transaction_idempotency_key";

    public async Task<bool> TryAddAsync(Transaction transaction, CancellationToken cancellationToken)
    {
        db.Transactions.Add(transaction);

        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateException ex) when (MySqlErrors.IsDuplicateKey(ex, IdempotencyKeyIndex))
        {
            // Stop tracking the rejected row, or a later SaveChangesAsync in this request would retry the insert.
            db.Entry(transaction).State = EntityState.Detached;
            return false;
        }
    }

    public async Task<Transaction?> GetByIdempotencyKeyAsync(string idempotencyKey, CancellationToken cancellationToken)
    {
        return await db.Transactions
            .AsNoTracking()
            .SingleOrDefaultAsync(t => t.IdempotencyKey == idempotencyKey, cancellationToken);
    }

    public async Task<Transaction?> GetByInvoiceNoAsync(string invoiceNo, CancellationToken cancellationToken)
    {
        return await db.Transactions
            .AsNoTracking()
            .SingleOrDefaultAsync(t => t.InvoiceNo == invoiceNo, cancellationToken);
    }

    public async Task SetPaymentSessionAsync(long id, string paymentToken, string redirectUrl, CancellationToken cancellationToken)
    {
        // Leaves the status alone: only the notification and Payment Inquiry decide the outcome.
        await db.Transactions
            .Where(t => t.Id == id)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(t => t.PaymentToken, paymentToken)
                .SetProperty(t => t.RedirectUrl, redirectUrl), cancellationToken);
    }

    public async Task<bool> MarkFailedIfPendingAsync(long id, string respCode, string respDesc, CancellationToken cancellationToken)
    {
        // One conditional UPDATE, not read-then-write: if a notification marks the row Succeeded at
        // the same moment, MySQL lets only one of the two updates match "status = 'Pending'".
        var updatedRows = await db.Transactions
            .Where(t => t.Id == id && t.Status == TransactionStatus.Pending)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(t => t.Status, TransactionStatus.Failed)
                .SetProperty(t => t.RespCode, respCode)
                .SetProperty(t => t.RespDesc, respDesc), cancellationToken);

        return updatedRows == 1;
    }
}
