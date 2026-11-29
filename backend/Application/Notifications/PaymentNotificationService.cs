using Application.Abstractions;
using Application.PaymentResults;
using Microsoft.Extensions.Logging;

namespace Application.Notifications;

// Handles the provider's backend notification, the source of truth for hosted-page payments.
// PaymentResultRecorder makes every step idempotent, so 2C2P may send the same notification again.
public class PaymentNotificationService(
    IPaymentGateway paymentGateway,
    ITransactionRepository transactionRepository,
    PaymentResultRecorder recorder,
    ILogger<PaymentNotificationService> logger)
{
    public async Task HandleAsync(string payload, CancellationToken ct)
    {
        // Verify first: nothing from an unverified payload may change a transaction.
        var result = await paymentGateway.ReadPaymentResultAsync(payload, ct);

        var transaction = await transactionRepository.GetByInvoiceNoAsync(result.InvoiceNo, ct);
        if (transaction is null)
        {
            // Our row always exists before the provider sees the invoiceNo, so this one isn't ours.
            // Returning normally (HTTP 200) stops the provider from retrying it forever.
            logger.LogWarning("Payment notification for unknown invoice {InvoiceNo} ignored", result.InvoiceNo);
            return;
        }

        await recorder.RecordAsync(transaction, result, ct);
    }
}
