using Application.Abstractions;

namespace Application.Customers;

public class CustomerService(ICustomerRepository customerRepository)
{
    public async Task<IReadOnlyList<CustomerResponse>> GetAllAsync(CancellationToken cancellationToken)
    {
        var customers = await customerRepository.GetAllAsync(cancellationToken);
        return customers.Select(CustomerResponse.From).ToList();
    }

    public async Task<CustomerResponse?> GetByIdAsync(int id, CancellationToken cancellationToken)
    {
        var customer = await customerRepository.GetByIdAsync(id, cancellationToken);
        return customer is null ? null : CustomerResponse.From(customer);
    }
}
