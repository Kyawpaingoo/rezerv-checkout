using Application.Abstractions.IRepository;
using Application.Abstractions.IServices;

namespace Application.Transactions;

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

    // Returns null when the invoice doesn't exist. Reads MySQL every time: the result page polls this
    // while the payment is Pending, so a cached status would hide the notification's update.
    public async Task<TransactionResponse?> GetByInvoiceNoAsync(string invoiceNo, CancellationToken ct)
    {
        var transaction = await _transactionRepository.GetByInvoiceNoAsync(invoiceNo, ct);
        if (transaction is null)
        {
            return null;
        }

        // The foreign key guarantees the product exists, so a missing one is a data bug (500).
        var product = await _productRepository.GetByIdAsync(transaction.ProductId, ct)
            ?? throw new InvalidOperationException($"Product {transaction.ProductId} of {invoiceNo} is missing.");

        // The channel code is the provider's own (e.g. 2C2P's MA), so the provider names it.
        var paymentMethod = transaction.PaymentChannel is null
            ? null
            : _paymentGateway.GetPaymentMethodName(transaction.PaymentChannel);

        return TransactionResponse.From(transaction, product, paymentMethod);
    }

    // Asks Payment Inquiry about a Pending payment (see PaymentInquiryService for what it may change),
    // then returns the fresh status. Returns null when the invoice doesn't exist.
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
