using Domain.Enums;

namespace Domain.Entities;

// A payment attempt and its result.
public class Transaction
{
    public long Id { get; set; }
    public int CustomerId { get; set; }
    public int ProductId { get; set; }
    public int? CustomerCardId { get; set; }      // card charged (saved-card payment) or card this payment saved

    public string InvoiceNo { get; set; }
    public string IdempotencyKey { get; set; }
    public decimal Amount { get; set; }           // copied from Product.Price at checkout
    public string Currency { get; set; }
    public TransactionStatus Status { get; set; }
    public string PaymentProvider { get; set; }   // IPaymentGateway.ProviderName, e.g. "2C2P"

    public string? PaymentToken { get; set; }     // from 2C2P Payment Token response
    public string? PaymentChannel { get; set; }   // notification channelCode
    public string? MaskedCardNo { get; set; }     // notification accountNo
    public string? ProviderRef { get; set; }      // notification tranRef
    public string? RespCode { get; set; }
    public string? RespDesc { get; set; }

    public DateTime CreatedAt { get; set; }
    public DateTime? PaidAt { get; set; }

    public Customer Customer { get; set; }
    public Product Product { get; set; }
    public CustomerCard? CustomerCard { get; set; }
    public string? RedirectUrl { get; set; }
}
