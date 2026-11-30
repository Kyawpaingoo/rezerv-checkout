using Application.Abstractions.IServices;
using Application.Notifications;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

[ApiController]
[Route("api/payments/2c2p/notification")]
public class PaymentNotificationsController : ControllerBase
{
    private readonly IPaymentNotificationService _notificationService;

    public PaymentNotificationsController(IPaymentNotificationService notificationService)
    {
        _notificationService = notificationService;
    }

    /// <summary>2C2P backend notification (backendReturnUrl). Verifies the signed payload and records the payment result.</summary>
    /// <remarks>
    /// Returns 200 for every verified notification, including duplicates and unknown invoices, so 2C2P
    /// stops retrying. Only a payload whose signature fails is rejected (400).
    /// </remarks>
    [HttpPost]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    public async Task<IActionResult> Receive(PaymentNotificationRequest request, CancellationToken ct)
    {
        await _notificationService.HandleAsync(request.Payload, ct);
        return Ok();
    }
}
