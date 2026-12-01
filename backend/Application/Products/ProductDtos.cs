using Domain.Entities;
using Domain.Enums;

namespace Application.Products;

/// <summary>A product shown in the checkout dropdown.</summary>
public record ProductResponse
{
    /// <example>3</example>
    public required int Id { get; init; }

    /// <example>Monthly Membership</example>
    public required string Name { get; init; }

    /// <example>Unlimited classes, billed monthly.</example>
    public required string Description { get; init; }

    /// <example>120.00</example>
    public required decimal Price { get; init; }

    /// <example>SGD</example>
    public required string Currency { get; init; }

    /// <summary>OneTime or Recurring (Recurring saves the card).</summary>
    /// <example>Recurring</example>
    public required PaymentType PaymentType { get; init; }

    /// <summary>Builds the response from a product.</summary>
    public static ProductResponse From(Product product) => new()
    {
        Id = product.Id,
        Name = product.Name,
        Description = product.Description,
        Price = product.Price,
        Currency = product.Currency,
        PaymentType = product.PaymentType,
    };
}
