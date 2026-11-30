namespace Application.Abstractions.IServices;

public interface IPaymentNotificationService
{
    // Verifies the provider's signed backend notification and records the payment result.
    Task HandleAsync(string payload, CancellationToken ct);
}
