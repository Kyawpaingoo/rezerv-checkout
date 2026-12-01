using Application.Abstractions.IServices;
using Application.Notifications;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

/// <summary>Endpoint for 2C2P backend notifications.</summary>
[ApiController]
[Route("api/payments/2c2p/notification")]
public class PaymentNotificationsController : ControllerBase
{
    private readonly IPaymentNotificationService _notificationService;

    public PaymentNotificationsController(IPaymentNotificationService notificationService)
    {
        _notificationService = notificationService;
    }

    /// <summary>Receives the 2C2P backend notification and records the payment result.</summary>
    [HttpPost]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    public async Task<IActionResult> Receive(PaymentNotificationRequest request, CancellationToken ct)
    {
        await _notificationService.HandleAsync(request.Payload, ct);
        return Ok();
    }
}
