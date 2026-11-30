using Application.Abstractions.IServices;
using Application.Transactions;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

[ApiController]
[Route("api/transactions")]
public class TransactionsController : ControllerBase
{
    private readonly ITransactionService _transactionService;

    public TransactionsController(ITransactionService transactionService)
    {
        _transactionService = transactionService;
    }

    /// <summary>Status and details of one payment, for the result page. Poll it while Status is Pending.</summary>
    [HttpGet("{invoiceNo}")]
    // no-store: the status changes when the notification arrives, so neither the browser nor a proxy may cache it.
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [ProducesResponseType<TransactionResponse>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<IActionResult> GetByInvoiceNo(string invoiceNo, CancellationToken ct)
    {
        var transaction = await _transactionService.GetByInvoiceNoAsync(invoiceNo, ct);
        if (transaction is null)
        {
            return TransactionNotFound(invoiceNo);
        }

        return Ok(transaction);
    }

    /// <summary>Asks 2C2P Payment Inquiry about a Pending payment, then returns its status.</summary>
    /// <remarks>
    /// The result page calls this while it polls after 3-D Secure or the hosted page. The answer is applied
    /// like a backend notification (verified, amount and currency checked, only while Pending). For a
    /// hosted-page payment it covers the case where no notification comes, e.g. the customer cancelled on
    /// the 2C2P page (0003 -> Failed). "Pending" or "transaction not found" answers leave it Pending.
    /// A transaction that is not Pending, or that never got a payment token, is returned unchanged without
    /// calling 2C2P.
    /// </remarks>
    [HttpPost("{invoiceNo}/inquiry")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [ProducesResponseType<TransactionResponse>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<IActionResult> Inquire(string invoiceNo, CancellationToken ct)
    {
        var transaction = await _transactionService.InquireAsync(invoiceNo, ct);
        if (transaction is null)
        {
            return TransactionNotFound(invoiceNo);
        }

        return Ok(transaction);
    }

    #region Private Methods
    private ObjectResult TransactionNotFound(string invoiceNo) => Problem(
        statusCode: StatusCodes.Status404NotFound,
        title: "Transaction not found",
        detail: $"Transaction {invoiceNo} does not exist.");
    #endregion
}
