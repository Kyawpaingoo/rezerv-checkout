using System.ComponentModel.DataAnnotations;
using Application.Abstractions.IServices;
using Application.Checkout;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

[ApiController]
[Route("api/checkout")]
public class CheckoutController : ControllerBase
{
    private readonly ICheckoutService _checkoutService;

    public CheckoutController(ICheckoutService checkoutService)
    {
        _checkoutService = checkoutService;
    }

    /// <summary>Starts a payment. A repeated Idempotency-Key returns the original response without calling 2C2P again.</summary>
    /// <remarks>
    /// New payment method: returns Pending with the 2C2P hosted-page redirectUrl.
    /// Saved card (customerCardId): charges the card directly and confirms it with Payment Inquiry, so the
    /// status is usually already Succeeded or Failed with redirectUrl null. It is Pending with a redirectUrl
    /// when the bank asks for 3-D Secure, and Pending without one when 2C2P could not confirm it yet.
    /// </remarks>
    /// <param name="request">Who pays for what, and optionally with which saved card.</param>
    /// <param name="idempotencyKey" example="3f2b8c1e-6d4a-4c7e-9b1a-2e5d7f8a9c01">
    /// A UUID made when the checkout page loads. Send the same value when retrying the same purchase,
    /// and a new one for a different purchase.
    /// </param>
    /// <param name="ct">Cancelled when the client disconnects.</param>
    /// <response code="200">The payment was started (or this key's original response is replayed).</response>
    /// <response code="400">Unknown customer or product, a card that isn't the customer's, or a missing or non-UUID Idempotency-Key.</response>
    /// <response code="409">A request with this Idempotency-Key is still in progress. Retry shortly with the same key.</response>
    /// <response code="502">2C2P could not be reached for the Payment Token. Nothing was charged; the transaction is marked Failed, so this key now replays that failure.</response>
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
