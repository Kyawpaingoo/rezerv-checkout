using Application.Customers;

namespace Application.Abstractions.IServices;

public interface ICustomerService
{
    Task<IReadOnlyList<CustomerResponse>> GetAllAsync(CancellationToken cancellationToken);

    // Returns null when the customer does not exist.
    Task<CustomerResponse?> GetByIdAsync(int id, CancellationToken cancellationToken);
}
