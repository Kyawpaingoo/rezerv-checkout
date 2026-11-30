using Application.Abstractions.IRepository;
using Application.Abstractions.IServices;
using Microsoft.Extensions.Logging;

namespace Application.Notifications;

// Handles the provider's backend notification, the source of truth for hosted-page payments.
// PaymentResultRecorder makes every step idempotent, so 2C2P may send the same notification again.
public class PaymentNotificationService : IPaymentNotificationService
{
    private readonly IPaymentGateway _paymentGateway;
    private readonly ITransactionRepository _transactionRepository;
    private readonly IPaymentResultRecorder _recorder;
    private readonly ILogger<PaymentNotificationService> _logger;

    public PaymentNotificationService(
        IPaymentGateway paymentGateway,
        ITransactionRepository transactionRepository,
        IPaymentResultRecorder recorder,
        ILogger<PaymentNotificationService> logger)
    {
        _paymentGateway = paymentGateway;
        _transactionRepository = transactionRepository;
        _recorder = recorder;
        _logger = logger;
    }

    public async Task HandleAsync(string payload, CancellationToken ct)
    {
        // Verify first: nothing from an unverified payload may change a transaction.
        var result = await _paymentGateway.ReadPaymentResultAsync(payload, ct);

        var transaction = await _transactionRepository.GetByInvoiceNoAsync(result.InvoiceNo, ct);
        if (transaction is null)
        {
            // Our row always exists before the provider sees the invoiceNo, so this one isn't ours.
            // Returning normally (HTTP 200) stops the provider from retrying it forever.
            _logger.LogWarning("Payment notification for unknown invoice {InvoiceNo} ignored", result.InvoiceNo);
            return;
        }

        await _recorder.RecordAsync(transaction, result, ct);
    }
}
