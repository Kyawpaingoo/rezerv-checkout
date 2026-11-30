using Application.Checkout;
using Domain.Entities;

namespace Application.Abstractions.IServices;

public interface ISavedCardPayment
{
    // Charges the saved card (Do Payment), then confirms the outcome with Payment Inquiry.
    Task<CheckoutResponse> PayAsync(Transaction transaction, string paymentToken, CustomerCard card);
}
