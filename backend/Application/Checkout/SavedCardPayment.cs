using Application.Abstractions.IRepository;
using Application.Abstractions.IServices;
using Application.Payments;
using Domain.Entities;
using Domain.Enums;
using Microsoft.Extensions.Logging;

namespace Application.Checkout;

// Charges a saved card (Do Payment) and confirms it with Payment Inquiry.
public class SavedCardPayment : ISavedCardPayment
{
    private readonly IPaymentGateway _paymentGateway;
    private readonly ITransactionRepository _transactionRepository;
    private readonly IPaymentInquiryService _inquiryService;
    private readonly ILogger<SavedCardPayment> _logger;

    public SavedCardPayment(
        IPaymentGateway paymentGateway,
        ITransactionRepository transactionRepository,
        IPaymentInquiryService inquiryService,
        ILogger<SavedCardPayment> logger)
    {
        _paymentGateway = paymentGateway;
        _transactionRepository = transactionRepository;
        _inquiryService = inquiryService;
        _logger = logger;
    }

    // Pays with the saved card; ignores client cancellation once charging starts.
    public async Task<CheckoutResponse> PayAsync(Transaction transaction, string paymentToken, CustomerCard card)
    {
        var payment = await ChargeAsync(transaction.InvoiceNo, paymentToken, card);

        if (payment?.RedirectUrl is string threeDSecureUrl)
        {
            // 3-D Secure required: send the browser there.
            await _transactionRepository.SetPaymentSessionAsync(
                transaction.Id, paymentToken, threeDSecureUrl, CancellationToken.None);
            return new CheckoutResponse(transaction.InvoiceNo, TransactionStatus.Pending, threeDSecureUrl);
        }

        // Saving the token marks the checkout as answered for replays.
        await _transactionRepository.SetPaymentSessionAsync(transaction.Id, paymentToken, null, CancellationToken.None);

        // Re-read so Inquiry sees the stored payment token.
        var answered = await ReadTransactionAsync(transaction.InvoiceNo);
        await _inquiryService.ConfirmAsync(answered, CancellationToken.None);

        var confirmed = await ReadTransactionAsync(transaction.InvoiceNo);
        return CheckoutResponse.From(confirmed);
    }

    #region Private Methods
    // Reloads the transaction from the database.
    private async Task<Transaction> ReadTransactionAsync(string invoiceNo) =>
        await _transactionRepository.GetByInvoiceNoAsync(invoiceNo, CancellationToken.None)
            ?? throw new InvalidOperationException($"Transaction {invoiceNo} disappeared during checkout.");

    // Calls Do Payment; returns null on gateway errors so Inquiry decides.
    private async Task<SavedCardPaymentResult?> ChargeAsync(string invoiceNo, string paymentToken, CustomerCard card)
    {
        var request = new SavedCardPaymentRequest(invoiceNo, paymentToken, card.CustomerToken);

        try
        {
            return await _paymentGateway.PaySavedCardAsync(request, CancellationToken.None);
        }
        catch (PaymentGatewayException ex)
        {
            _logger.LogWarning(ex, "Do Payment for {InvoiceNo} did not answer; asking Payment Inquiry", invoiceNo);
            return null;
        }
    }
    #endregion
}
