using Application.Transactions;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

[ApiController]
[Route("api/transactions")]
public class TransactionsController(TransactionService transactionService) : ControllerBase
{
    /// <summary>Status and details of one payment, for the result page. Poll it while Status is Pending.</summary>
    [HttpGet("{invoiceNo}")]
    // no-store: the status changes when the notification arrives, so neither the browser nor a proxy may cache it.
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [ProducesResponseType<TransactionResponse>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<IActionResult> GetByInvoiceNo(string invoiceNo, CancellationToken ct)
    {
        var transaction = await transactionService.GetByInvoiceNoAsync(invoiceNo, ct);
        if (transaction is null)
        {
            return TransactionNotFound(invoiceNo);
        }

        return Ok(transaction);
    }

    /// <summary>Confirms a Pending saved-card payment with 2C2P Payment Inquiry, then returns its status.</summary>
    /// <remarks>
    /// The result page calls this when the browser comes back from 3-D Secure, and on "Check again".
    /// Only a Pending saved-card payment is sent to 2C2P. Any other transaction is returned unchanged:
    /// hosted-page payments are confirmed by the backend notification.
    /// </remarks>
    [HttpPost("{invoiceNo}/inquiry")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [ProducesResponseType<TransactionResponse>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<IActionResult> Inquire(string invoiceNo, CancellationToken ct)
    {
        var transaction = await transactionService.InquireAsync(invoiceNo, ct);
        if (transaction is null)
        {
            return TransactionNotFound(invoiceNo);
        }

        return Ok(transaction);
    }

    private ObjectResult TransactionNotFound(string invoiceNo) => Problem(
        statusCode: StatusCodes.Status404NotFound,
        title: "Transaction not found",
        detail: $"Transaction {invoiceNo} does not exist.");
}
