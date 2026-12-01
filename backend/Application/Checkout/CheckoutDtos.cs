using Domain.Entities;
using Domain.Enums;

namespace Application.Checkout;

/// <summary>Body of POST /api/checkout.</summary>
/// <param name="CustomerId" example="1">Customer id.</param>
/// <param name="ProductId" example="3">Product id.</param>
/// <param name="CustomerCardId" example="10">Saved card id, or null to use the hosted page.</param>
public record CheckoutRequest(int CustomerId, int ProductId, int? CustomerCardId);

/// <summary>Result of POST /api/checkout.</summary>
/// <param name="InvoiceNo" example="INV20261129080000123456">Invoice number used to read the result.</param>
/// <param name="Status" example="Pending">Current payment status.</param>
/// <param name="RedirectUrl" example="https://sandbox-pgw-ui.2c2p.com/payment/4.3/#/token/kSAops9Zwhos8hSTSeLTUcCZ">2C2P or 3-D Secure page to open, or null.</param>
public record CheckoutResponse(string InvoiceNo, TransactionStatus Status, string? RedirectUrl)
{
    /// <summary>Builds the response from a transaction.</summary>
    public static CheckoutResponse From(Transaction t) => new(t.InvoiceNo, t.Status, t.RedirectUrl);
}

/// <summary>Validated customer, product and optional saved card.</summary>
public record CheckoutOrder(Customer Customer, Product Product, CustomerCard? Card);
