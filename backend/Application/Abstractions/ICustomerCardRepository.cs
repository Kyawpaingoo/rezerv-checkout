using Domain.Entities;

namespace Application.Abstractions;

public interface ICustomerCardRepository
{
    Task<IReadOnlyList<CustomerCard>> GetByCustomerIdAsync(int customerId, CancellationToken cancellationToken);
}
