using Application.Abstractions;
using Application.PaymentResults;

namespace Application.Transactions;

public class TransactionService(
    ITransactionRepository transactionRepository,
    IProductRepository productRepository,
    IPaymentGateway paymentGateway,
    PaymentInquiryService inquiryService)
{
    // Returns null when the invoice doesn't exist. Reads MySQL every time: the result page polls this
    // while the payment is Pending, so a cached status would hide the notification's update.
    public async Task<TransactionResponse?> GetByInvoiceNoAsync(string invoiceNo, CancellationToken ct)
    {
        var transaction = await transactionRepository.GetByInvoiceNoAsync(invoiceNo, ct);
        if (transaction is null)
        {
            return null;
        }

        // The foreign key guarantees the product exists, so a missing one is a data bug (500).
        var product = await productRepository.GetByIdAsync(transaction.ProductId, ct)
            ?? throw new InvalidOperationException($"Product {transaction.ProductId} of {invoiceNo} is missing.");

        // The channel code is the provider's own (e.g. 2C2P's MA), so the provider names it.
        var paymentMethod = transaction.PaymentChannel is null
            ? null
            : paymentGateway.GetPaymentMethodName(transaction.PaymentChannel);

        return TransactionResponse.From(transaction, product, paymentMethod);
    }

    // Asks Payment Inquiry for a Pending saved-card payment (e.g. after 3-D Secure), then returns the
    // fresh status. Other transactions are returned unchanged. Returns null when the invoice doesn't exist.
    public async Task<TransactionResponse?> InquireAsync(string invoiceNo, CancellationToken ct)
    {
        var transaction = await transactionRepository.GetByInvoiceNoAsync(invoiceNo, ct);
        if (transaction is null)
        {
            return null;
        }

        await inquiryService.ConfirmAsync(transaction, ct);

        return await GetByInvoiceNoAsync(invoiceNo, ct);
    }
}
