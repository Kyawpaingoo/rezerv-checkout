using Application.Abstractions;
using Application.Payments;
using Domain.Entities;
using Domain.Enums;
using Microsoft.Extensions.Logging;

namespace Application.PaymentResults;

// Confirms a saved-card payment with Payment Inquiry: right after Do Payment in checkout, and when
// the browser comes back from 3-D Secure (POST /api/transactions/{invoiceNo}/inquiry).
public class PaymentInquiryService(
    IPaymentGateway paymentGateway,
    PaymentResultRecorder recorder,
    ILogger<PaymentInquiryService> logger)
{
    public async Task ConfirmAsync(Transaction transaction, CancellationToken ct)
    {
        // Hosted-page payments are confirmed by the backend notification, and the customer may
        // still be on the hosted page, so only saved-card payments are asked about here. Checkout sets
        // CustomerCardId only for a saved card; a Recurring payment links the card it saved only after
        // it Succeeded, so a Pending row with a card is always a saved-card payment.
        if (transaction.Status != TransactionStatus.Pending || transaction.CustomerCardId is null)
        {
            return;
        }

        PaymentResult result;
        try
        {
            result = await paymentGateway.InquireAsync(transaction.InvoiceNo, ct);
        }
        catch (PaymentGatewayException ex)
        {
            // The outcome is unknown, so the row stays Pending: the result page can check again
            // and the backend notification may still arrive.
            logger.LogWarning(ex, "Payment Inquiry for {InvoiceNo} failed; the transaction stays Pending",
                transaction.InvoiceNo);
            return;
        }

        if (result.InvoiceNo != transaction.InvoiceNo)
        {
            logger.LogError("Payment Inquiry for {InvoiceNo} answered for invoice {ReportedInvoiceNo}; ignored",
                transaction.InvoiceNo, result.InvoiceNo);
            return;
        }

        await recorder.RecordAsync(transaction, result, ct);
    }
}
