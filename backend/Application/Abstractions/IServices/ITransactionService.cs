using Application.Transactions;

namespace Application.Abstractions.IServices;

// Reads and refreshes transactions.
public interface ITransactionService
{
    // Gets a transaction by invoice number, or null.
    Task<TransactionResponse?> GetByInvoiceNoAsync(string invoiceNo, CancellationToken ct);

    // Refreshes a Pending payment via Payment Inquiry, then returns it.
    Task<TransactionResponse?> InquireAsync(string invoiceNo, CancellationToken ct);
}
