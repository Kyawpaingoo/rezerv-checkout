using Application.Customers;

namespace Application.Abstractions.IServices;

// Reads customers.
public interface ICustomerService
{
    // Lists all customers.
    Task<IReadOnlyList<CustomerResponse>> GetAllAsync(CancellationToken cancellationToken);

    // Gets a customer by id, or null.
    Task<CustomerResponse?> GetByIdAsync(int id, CancellationToken cancellationToken);
}
