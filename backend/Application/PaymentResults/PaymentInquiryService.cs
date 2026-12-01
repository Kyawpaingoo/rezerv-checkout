using Application.Abstractions.IServices;
using Application.Payments;
using Domain.Entities;
using Domain.Enums;
using Microsoft.Extensions.Logging;

namespace Application.PaymentResults;

// Confirms Pending payments with 2C2P Payment Inquiry.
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

    // Asks the provider about a Pending payment and records the answer.
    public async Task ConfirmAsync(Transaction transaction, CancellationToken ct)
    {
        if (transaction.Status != TransactionStatus.Pending)
        {
            return;
        }

        // No payment token: nothing to ask the provider about.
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
            // Outcome unknown: keep it Pending.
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
