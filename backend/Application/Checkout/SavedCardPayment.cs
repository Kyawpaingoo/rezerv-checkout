using Application.Abstractions.IRepository;
using Application.Abstractions.IServices;
using Application.Payments;
using Domain.Entities;
using Domain.Enums;
using Microsoft.Extensions.Logging;

namespace Application.Checkout;

// Second half of a saved-card checkout, after the Payment Token: charge the card (Do Payment),
// then confirm the outcome with Payment Inquiry. Do Payment's answer alone never marks a payment
// Succeeded, because only the notification or Payment Inquiry may do that.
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

    // CancellationToken.None throughout: once the card may be charged, a client that disconnects
    // must not stop us from recording what happened.
    public async Task<CheckoutResponse> PayAsync(Transaction transaction, string paymentToken, CustomerCard card)
    {
        var payment = await ChargeAsync(transaction.InvoiceNo, paymentToken, card);

        if (payment?.RedirectUrl is string threeDSecureUrl)
        {
            // The bank wants 3-D Secure: the browser goes there, and Inquiry runs when it comes back.
            await _transactionRepository.SetPaymentSessionAsync(
                transaction.Id, paymentToken, threeDSecureUrl, CancellationToken.None);
            return new CheckoutResponse(transaction.InvoiceNo, TransactionStatus.Pending, threeDSecureUrl);
        }

        // Saving the token marks this checkout as answered, so a replay of the same Idempotency-Key
        // returns this response instead of "in progress" (see CheckoutService.ReturnExistingCheckout).
        await _transactionRepository.SetPaymentSessionAsync(transaction.Id, paymentToken, null, CancellationToken.None);

        // Inquiry checks the row as stored (with its payment token now), not the copy checkout created.
        var answered = await ReadTransactionAsync(transaction.InvoiceNo);
        await _inquiryService.ConfirmAsync(answered, CancellationToken.None);

        var confirmed = await ReadTransactionAsync(transaction.InvoiceNo);
        return CheckoutResponse.From(confirmed);
    }

    #region Private Methods
    private async Task<Transaction> ReadTransactionAsync(string invoiceNo) =>
        await _transactionRepository.GetByInvoiceNoAsync(invoiceNo, CancellationToken.None)
            ?? throw new InvalidOperationException($"Transaction {invoiceNo} disappeared during checkout.");

    // Returns null when the provider could not be reached or answered with something unreadable.
    // The card may still have been charged, so that is not a failure: Payment Inquiry decides.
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
