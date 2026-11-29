using Application.Checkout;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers
{
    [Route("api/checkout")]
    [ApiController]
    public class CheckoutController(CheckoutService checkout): ControllerBase
    {
        [HttpPost]
        [ProducesResponseType<CheckoutResponse>(StatusCodes.Status200OK, "application/json")]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status502BadGateway, "application/problem+json")]

        public async Task<IActionResult> CreateCheckout([FromBody]CheckoutRequest request, 
            [FromHeader(Name = "Idempotency-Key")] string idempotencyKey, CancellationToken ct)
        {
            var response = await checkout.CheckoutAsync(request, idempotencyKey, ct);
            return Ok(response);
        }
    }
}
