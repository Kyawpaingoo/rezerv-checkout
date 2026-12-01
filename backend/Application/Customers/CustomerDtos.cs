using Domain.Entities;

namespace Application.Customers;

/// <summary>A customer shown in the checkout dropdown.</summary>
public record CustomerResponse
{
    /// <example>1</example>
    public required int Id { get; init; }

    /// <example>Aisha</example>
    public required string FirstName { get; init; }

    /// <example>Tan</example>
    public required string LastName { get; init; }

    /// <example>aisha.tan@example.com</example>
    public required string Email { get; init; }

    /// <example>Aisha Tan</example>
    public required string FullName { get; init; }

    /// <summary>Builds the response from a customer.</summary>
    public static CustomerResponse From(Customer customer) => new()
    {
        Id = customer.Id,
        FirstName = customer.FirstName,
        LastName = customer.LastName,
        Email = customer.Email,
        FullName = customer.FullName,
    };
}
