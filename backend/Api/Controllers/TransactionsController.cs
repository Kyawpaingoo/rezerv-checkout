using Application.Abstractions.IServices;
using Application.Transactions;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

/// <summary>Endpoints for reading and refreshing payment status.</summary>
[ApiController]
[Route("api/transactions")]
public class TransactionsController : ControllerBase
{
    private readonly ITransactionService _transactionService;

    public TransactionsController(ITransactionService transactionService)
    {
        _transactionService = transactionService;
    }

    /// <summary>Gets a payment's status and details.</summary>
    [HttpGet("{invoiceNo}")]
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

    /// <summary>Checks a Pending payment with 2C2P Payment Inquiry and returns its status.</summary>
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
    // Builds a 404 response for an unknown invoice.
    private ObjectResult TransactionNotFound(string invoiceNo) => Problem(
        statusCode: StatusCodes.Status404NotFound,
        title: "Transaction not found",
        detail: $"Transaction {invoiceNo} does not exist.");
    #endregion
}
