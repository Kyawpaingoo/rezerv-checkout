using Domain.Entities;

namespace Application.Abstractions.IServices;

public interface IPaymentInquiryService
{
    // Asks the provider about a Pending payment and records the answer; does nothing for a final one.
    Task ConfirmAsync(Transaction transaction, CancellationToken ct);
}
