using Application.Abstractions.IRepository;
using Application.Payments;
using Domain.Entities;
using Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace Infra.Persistence.Repositories;

// EF Core repository for transactions.
internal sealed class TransactionRepository : ITransactionRepository
{
    private const string IdempotencyKeyIndex = "ux_transaction_idempotency_key";
    private const string InvoiceNoIndex = "ux_transaction_invoice_no";

    private readonly CheckoutDbContext _dbContext;

    public TransactionRepository(CheckoutDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    // Inserts a transaction and reports duplicate keys.
    public async Task<TransactionInsertResult> InsertAsync(Transaction transaction, CancellationToken cancellationToken)
    {
        _dbContext.Transactions.Add(transaction);

        try
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
            return TransactionInsertResult.Inserted;
        }
        catch (DbUpdateException ex) when (MySqlErrors.IsDuplicateKey(ex, IdempotencyKeyIndex))
        {
            StopTracking(transaction);
            return TransactionInsertResult.DuplicateIdempotencyKey;
        }
        catch (DbUpdateException ex) when (MySqlErrors.IsDuplicateKey(ex, InvoiceNoIndex))
        {
            StopTracking(transaction);
            return TransactionInsertResult.DuplicateInvoiceNo;
        }
    }

    // Gets a transaction by idempotency key, or null.
    public async Task<Transaction?> GetByIdempotencyKeyAsync(string idempotencyKey, CancellationToken cancellationToken)
    {
        return await _dbContext.Transactions
            .AsNoTracking()
            .SingleOrDefaultAsync(t => t.IdempotencyKey == idempotencyKey, cancellationToken);
    }

    // Gets a transaction by invoice number, or null.
    public async Task<Transaction?> GetByInvoiceNoAsync(string invoiceNo, CancellationToken cancellationToken)
    {
        return await _dbContext.Transactions
            .AsNoTracking()
            .SingleOrDefaultAsync(t => t.InvoiceNo == invoiceNo, cancellationToken);
    }

    // Saves the payment token and redirect URL.
    public async Task SetPaymentSessionAsync(long id, string paymentToken, string? redirectUrl, CancellationToken cancellationToken)
    {
        // Status is left unchanged.
        await _dbContext.Transactions
            .Where(t => t.Id == id)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(t => t.PaymentToken, paymentToken)
                .SetProperty(t => t.RedirectUrl, redirectUrl), cancellationToken);
    }

    // Links a saved card to the transaction.
    public async Task<bool> LinkCardIfUnsetAsync(long id, int customerCardId, CancellationToken ct)
    {
        // Only if no card is linked yet.
        var updatedRows = await _dbContext.Transactions
            .Where(t => t.Id == id && t.CustomerCardId == null)
            .ExecuteUpdateAsync(setters => setters.SetProperty(t => t.CustomerCardId, customerCardId), ct);

        return updatedRows == 1;
    }

    // Marks a Pending transaction Succeeded.
    public async Task<bool> MarkSucceedIfPendingAsync(
        long id, PaymentResult result, DateTime paidAt, CancellationToken ct)
    {
        // Conditional update so only one concurrent result wins.
        var updatedRows = await _dbContext.Transactions
            .Where(t => t.Id == id && t.Status == TransactionStatus.Pending)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(t => t.Status, TransactionStatus.Succeeded)
                .SetProperty(t => t.PaymentChannel, result.PaymentChannel)
                .SetProperty(t => t.MaskedCardNo, result.MaskedCardNo)
                .SetProperty(t => t.ProviderRef, result.ProviderRef)
                .SetProperty(t => t.RespCode, result.RespCode)
                .SetProperty(t => t.RespDesc, result.RespDesc)
                .SetProperty(t => t.PaidAt, paidAt), ct);

        return updatedRows == 1;
    }

    // Marks a Pending transaction Failed.
    public async Task<bool> MarkFailedIfPendingAsync(long id, string respCode, string respDesc, CancellationToken cancellationToken)
    {
        // Conditional update so only one concurrent result wins.
        var updatedRows = await _dbContext.Transactions
            .Where(t => t.Id == id && t.Status == TransactionStatus.Pending)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(t => t.Status, TransactionStatus.Failed)
                .SetProperty(t => t.RespCode, respCode)
                .SetProperty(t => t.RespDesc, respDesc), cancellationToken);

        return updatedRows == 1;
    }

    #region Private Methods
    // Detaches a rejected insert so it is not retried.
    private void StopTracking(Transaction transaction)
    {
        _dbContext.Entry(transaction).State = EntityState.Detached;
    }
    #endregion
}
