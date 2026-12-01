using Application.Payments;
using Domain.Entities;

namespace Application.Abstractions.IServices;

// Saves verified payment results on transactions.
public interface IPaymentResultRecorder
{
    // Applies a verified payment result; safe to repeat.
    Task RecordAsync(Transaction transaction, PaymentResult result, CancellationToken ct);
}
