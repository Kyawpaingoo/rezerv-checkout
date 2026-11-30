using Domain.Entities;

namespace Application.CustomerCards;

/// <summary>A saved card shown in the checkout dropdown. The 2C2P customer token is never returned.</summary>
public record CustomerCardResponse
{
    /// <summary>Send this as customerCardId to pay with the saved card.</summary>
    /// <example>1</example>
    public required int Id { get; init; }

    /// <example>411111XXXXXX1111</example>
    public required string MaskedCardNo { get; init; }

    /// <example>2026-11-27T08:30:00Z</example>
    public required DateTime CreatedAt { get; init; }

    public static CustomerCardResponse From(CustomerCard card) => new()
    {
        Id = card.Id,
        MaskedCardNo = card.MaskedCardNo,
        CreatedAt = card.CreatedAt,
    };
}
