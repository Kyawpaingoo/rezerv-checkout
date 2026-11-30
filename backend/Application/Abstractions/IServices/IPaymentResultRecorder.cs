using Application.Payments;
using Domain.Entities;

namespace Application.Abstractions.IServices;

public interface IPaymentResultRecorder
{
    // Applies a verified result (notification or Payment Inquiry); safe to call again with the same result.
    Task RecordAsync(Transaction transaction, PaymentResult result, CancellationToken ct);
}
