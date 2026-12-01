using Application.Abstractions.IRepository;
using Application.Abstractions.IServices;
using Microsoft.Extensions.Logging;

namespace Application.Notifications;

// Handles provider backend notifications for payment results.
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

    // Verifies the notification and records the result.
    public async Task HandleAsync(string payload, CancellationToken ct)
    {
        // Verify before trusting anything in the payload.
        var result = await _paymentGateway.ReadPaymentResultAsync(payload, ct);

        var transaction = await _transactionRepository.GetByInvoiceNoAsync(result.InvoiceNo, ct);
        if (transaction is null)
        {
            // Not our invoice: return 200 so the provider stops retrying.
            _logger.LogWarning("Payment notification for unknown invoice {InvoiceNo} ignored", result.InvoiceNo);
            return;
        }

        await _recorder.RecordAsync(transaction, result, ct);
    }
}
