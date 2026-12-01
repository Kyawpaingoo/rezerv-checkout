namespace Application.Abstractions.IServices;

// Handles provider backend notifications.
public interface IPaymentNotificationService
{
    // Verifies a backend notification and records the result.
    Task HandleAsync(string payload, CancellationToken ct);
}
