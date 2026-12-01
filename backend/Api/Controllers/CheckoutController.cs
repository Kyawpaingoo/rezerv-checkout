using System.ComponentModel.DataAnnotations;
using Application.Abstractions.IServices;
using Application.Checkout;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

/// <summary>Endpoint for starting a checkout.</summary>
[ApiController]
[Route("api/checkout")]
public class CheckoutController : ControllerBase
{
    private readonly ICheckoutService _checkoutService;

    public CheckoutController(ICheckoutService checkoutService)
    {
        _checkoutService = checkoutService;
    }

    /// <summary>Starts a payment; a repeated Idempotency-Key replays the original response.</summary>
    /// <param name="request">Customer, product and optional saved card.</param>
    /// <param name="idempotencyKey" example="3f2b8c1e-6d4a-4c7e-9b1a-2e5d7f8a9c01">UUID; reuse it when retrying the same purchase.</param>
    /// <param name="ct">Cancelled when the client disconnects.</param>
    /// <response code="200">Payment started or replayed.</response>
    /// <response code="400">Invalid request or Idempotency-Key.</response>
    /// <response code="409">Same Idempotency-Key still in progress.</response>
    /// <response code="502">2C2P could not be reached.</response>
    [HttpPost]
    [ProducesResponseType<CheckoutResponse>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status502BadGateway, "application/problem+json")]
    public async Task<IActionResult> CreateCheckout(
        [FromBody] CheckoutRequest request,
        [FromHeader(Name = "Idempotency-Key"), Required] string idempotencyKey,
        CancellationToken ct)
    {
        var response = await _checkoutService.CheckoutAsync(request, idempotencyKey, ct);
        return Ok(response);
    }
}
