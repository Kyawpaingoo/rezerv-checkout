using Domain.Entities;

namespace Application.Abstractions.IRepository;

// Data access for customers.
public interface ICustomerRepository
{
    // Lists all customers.
    Task<IReadOnlyList<Customer>> GetAllAsync(CancellationToken cancellationToken);

    // Gets a customer by id, or null.
    Task<Customer?> GetByIdAsync(int id, CancellationToken cancellationToken);
}
