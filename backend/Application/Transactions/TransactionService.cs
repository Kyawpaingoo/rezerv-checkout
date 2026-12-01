using Application.Abstractions.IRepository;
using Application.Abstractions.IServices;

namespace Application.Transactions;

// Reads transactions for the result page.
public class TransactionService : ITransactionService
{
    private readonly ITransactionRepository _transactionRepository;
    private readonly IProductRepository _productRepository;
    private readonly IPaymentGateway _paymentGateway;
    private readonly IPaymentInquiryService _inquiryService;

    public TransactionService(
        ITransactionRepository transactionRepository,
        IProductRepository productRepository,
        IPaymentGateway paymentGateway,
        IPaymentInquiryService inquiryService)
    {
        _transactionRepository = transactionRepository;
        _productRepository = productRepository;
        _paymentGateway = paymentGateway;
        _inquiryService = inquiryService;
    }

    // Gets a transaction by invoice number (never cached), or null.
    public async Task<TransactionResponse?> GetByInvoiceNoAsync(string invoiceNo, CancellationToken ct)
    {
        var transaction = await _transactionRepository.GetByInvoiceNoAsync(invoiceNo, ct);
        if (transaction is null)
        {
            return null;
        }

        // Product must exist (foreign key).
        var product = await _productRepository.GetByIdAsync(transaction.ProductId, ct)
            ?? throw new InvalidOperationException($"Product {transaction.ProductId} of {invoiceNo} is missing.");

        // Ask the provider for a readable channel name.
        var paymentMethod = transaction.PaymentChannel is null
            ? null
            : _paymentGateway.GetPaymentMethodName(transaction.PaymentChannel);

        return TransactionResponse.From(transaction, product, paymentMethod);
    }

    // Refreshes a Pending payment via Payment Inquiry, then returns it, or null.
    public async Task<TransactionResponse?> InquireAsync(string invoiceNo, CancellationToken ct)
    {
        var transaction = await _transactionRepository.GetByInvoiceNoAsync(invoiceNo, ct);
        if (transaction is null)
        {
            return null;
        }

        await _inquiryService.ConfirmAsync(transaction, ct);

        return await GetByInvoiceNoAsync(invoiceNo, ct);
    }
}
