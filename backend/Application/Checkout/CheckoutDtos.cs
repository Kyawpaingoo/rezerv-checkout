using Domain.Entities;
using Domain.Enums;

namespace Application.Checkout;

/// <summary>Body of POST /api/checkout.</summary>
/// <param name="CustomerId" example="1">A seeded customer (GET /api/customers).</param>
/// <param name="ProductId" example="3">A seeded product (GET /api/products).</param>
/// <param name="CustomerCardId" example="10">
/// A saved card of this customer (GET /api/customers/{id}/cards) to charge without the hosted page.
/// Leave it null to pay with a new payment method on the 2C2P hosted page.
/// </param>
public record CheckoutRequest(int CustomerId, int ProductId, int? CustomerCardId);

/// <summary>Result of POST /api/checkout. A repeated Idempotency-Key returns this same response again.</summary>
/// <param name="InvoiceNo" example="INV20261129080000123456">Our invoice number, also sent to 2C2P. Use it to read the result.</param>
/// <param name="Status" example="Pending">
/// Pending for a hosted-page payment; Succeeded or Failed when a saved-card payment was confirmed at once.
/// </param>
/// <param name="RedirectUrl" example="https://sandbox-pgw-ui.2c2p.com/payment/4.3/#/token/kSAops9Zwhos8hSTSeLTUcCZ">
/// Where to send the browser: the 2C2P hosted page, or the bank's 3-D Secure page for a saved card.
/// Null when there is nowhere to go but the result page.
/// </param>
public record CheckoutResponse(string InvoiceNo, TransactionStatus Status, string? RedirectUrl)
{
    public static CheckoutResponse From(Transaction t) => new(t.InvoiceNo, t.Status, t.RedirectUrl);
}

public record CheckoutOrder(Customer Customer, Product Product, CustomerCard? Card);
