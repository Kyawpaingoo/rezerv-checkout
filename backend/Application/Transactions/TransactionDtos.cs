using Domain.Entities;
using Domain.Enums;

namespace Application.Transactions;

/// <summary>A payment as shown on the result page.</summary>
public record TransactionResponse
{
    /// <example>INV20261129080000123456</example>
    public required string InvoiceNo { get; init; }

    /// <summary>Pending until 2C2P confirms the outcome.</summary>
    /// <example>Succeeded</example>
    public required TransactionStatus Status { get; init; }

    /// <summary>Used to retry a failed payment from checkout.</summary>
    /// <example>1</example>
    public required int CustomerId { get; init; }

    /// <example>3</example>
    public required int ProductId { get; init; }

    /// <example>Monthly Membership</example>
    public required string ProductName { get; init; }

    /// <example>120.00</example>
    public required decimal Amount { get; init; }

    /// <example>SGD</example>
    public required string Currency { get; init; }

    /// <summary>Provider channel code, e.g. MA.</summary>
    /// <example>MA</example>
    public string? PaymentChannel { get; init; }

    /// <summary>Readable payment method, e.g. Mastercard.</summary>
    /// <example>Mastercard</example>
    public string? PaymentMethod { get; init; }

    /// <summary>Masked card or account number.</summary>
    /// <example>411111XXXXXX1111</example>
    public string? MaskedCardNo { get; init; }

    /// <summary>Provider's reason when the payment failed.</summary>
    public string? FailureReason { get; init; }

    /// <example>2026-11-29T08:00:00Z</example>
    public required DateTime CreatedAt { get; init; }

    /// <example>2026-11-29T08:01:30Z</example>
    public DateTime? PaidAt { get; init; }

    /// <summary>Builds the response from a transaction and its product.</summary>
    public static TransactionResponse From(Transaction transaction, Product product, string? paymentMethod) => new()
    {
        InvoiceNo = transaction.InvoiceNo,
        Status = transaction.Status,
        CustomerId = transaction.CustomerId,
        ProductId = transaction.ProductId,
        ProductName = product.Name,
        Amount = transaction.Amount,
        Currency = transaction.Currency,
        PaymentChannel = transaction.PaymentChannel,
        PaymentMethod = paymentMethod,
        MaskedCardNo = transaction.MaskedCardNo,
        FailureReason = transaction.Status == TransactionStatus.Failed ? transaction.RespDesc : null,
        CreatedAt = transaction.CreatedAt,
        PaidAt = transaction.PaidAt,
    };
}
