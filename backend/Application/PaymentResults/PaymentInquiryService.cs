using Application.Abstractions.IServices;
using Application.Payments;
using Domain.Entities;
using Domain.Enums;
using Microsoft.Extensions.Logging;

namespace Application.PaymentResults;

// Confirms a Pending payment with Payment Inquiry: right after Do Payment in checkout, and from the
// result page (POST /api/transactions/{invoiceNo}/inquiry) while it polls after 3-D Secure or the hosted
// page. The answer is treated exactly like a backend notification. For a hosted-page payment this is the
// fallback when no notification comes, e.g. 2C2P sends none when the customer cancels (0003 -> Failed).
// While the customer is still paying, 2C2P answers "pending" or "not found", which the provider maps
// to PaymentOutcome.Pending, so the row is left alone.
public class PaymentInquiryService : IPaymentInquiryService
{
    private readonly IPaymentGateway _paymentGateway;
    private readonly IPaymentResultRecorder _recorder;
    private readonly ILogger<PaymentInquiryService> _logger;

    public PaymentInquiryService(
        IPaymentGateway paymentGateway,
        IPaymentResultRecorder recorder,
        ILogger<PaymentInquiryService> logger)
    {
        _paymentGateway = paymentGateway;
        _recorder = recorder;
        _logger = logger;
    }

    public async Task ConfirmAsync(Transaction transaction, CancellationToken ct)
    {
        if (transaction.Status != TransactionStatus.Pending)
        {
            return;
        }

        // No payment token: checkout never got an answer from the provider, so the customer was never
        // sent to a payment page and there is nothing to ask about.
        if (transaction.PaymentToken is null)
        {
            return;
        }

        PaymentResult result;
        try
        {
            result = await _paymentGateway.InquireAsync(transaction.InvoiceNo, ct);
        }
        catch (PaymentGatewayException ex)
        {
            // The outcome is unknown, so the row stays Pending: the result page can check again
            // and the backend notification may still arrive.
            _logger.LogWarning(ex, "Payment Inquiry for {InvoiceNo} failed; the transaction stays Pending",
                transaction.InvoiceNo);
            return;
        }

        if (result.InvoiceNo != transaction.InvoiceNo)
        {
            _logger.LogError("Payment Inquiry for {InvoiceNo} answered for invoice {ReportedInvoiceNo}; ignored",
                transaction.InvoiceNo, result.InvoiceNo);
            return;
        }

        await _recorder.RecordAsync(transaction, result, ct);
    }
}
