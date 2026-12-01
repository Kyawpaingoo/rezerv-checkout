using Domain.Entities;

namespace Application.CustomerCards;

/// <summary>A saved card shown in the checkout dropdown.</summary>
public record CustomerCardResponse
{
    /// <summary>Send as customerCardId to pay with this card.</summary>
    /// <example>1</example>
    public required int Id { get; init; }

    /// <example>411111XXXXXX1111</example>
    public required string MaskedCardNo { get; init; }

    /// <example>2026-11-27T08:30:00Z</example>
    public required DateTime CreatedAt { get; init; }

    /// <summary>Builds the response from a saved card.</summary>
    public static CustomerCardResponse From(CustomerCard card) => new()
    {
        Id = card.Id,
        MaskedCardNo = card.MaskedCardNo,
        CreatedAt = card.CreatedAt,
    };
}
