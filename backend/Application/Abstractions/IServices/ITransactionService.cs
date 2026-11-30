using Application.Transactions;

namespace Application.Abstractions.IServices;

public interface ITransactionService
{
    // Returns null when the invoice doesn't exist.
    Task<TransactionResponse?> GetByInvoiceNoAsync(string invoiceNo, CancellationToken ct);

    // Runs Payment Inquiry for a Pending payment, then returns its status. Null when the invoice doesn't exist.
    Task<TransactionResponse?> InquireAsync(string invoiceNo, CancellationToken ct);
}
