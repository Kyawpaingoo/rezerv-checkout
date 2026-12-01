using Domain.Entities;

namespace Application.Abstractions.IServices;

// Confirms Pending payments with the provider.
public interface IPaymentInquiryService
{
    // Checks a Pending payment with the provider and records the answer.
    Task ConfirmAsync(Transaction transaction, CancellationToken ct);
}
