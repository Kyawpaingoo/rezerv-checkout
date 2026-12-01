using Application.Checkout;
using Domain.Entities;

namespace Application.Abstractions.IServices;

// Pays with a customer's saved card.
public interface ISavedCardPayment
{
    // Charges a saved card and confirms the outcome.
    Task<CheckoutResponse> PayAsync(Transaction transaction, string paymentToken, CustomerCard card);
}
