using Domain.Entities;
using Domain.Enums;

namespace Application.Checkout;

public record CheckoutRequest(int CustomerId, int ProductId, int? CustomerCardId);

public record CheckoutResponse(string InvoiceNo, TransactionStatus Status, string? RedirectUrl)
{
    public static CheckoutResponse From(Transaction t) => new(t.InvoiceNo, t.Status, t.RedirectUrl);
}

public record CheckoutOrder(Customer Customer, Product Product, CustomerCard? Card);
