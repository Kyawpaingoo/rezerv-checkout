using Application.Abstractions;

namespace Application.Customers;

public class CustomerService(ICustomerRepository customerRepository, ICacheService cache)
{
    public async Task<IReadOnlyList<CustomerResponse>> GetAllAsync(CancellationToken cancellationToken)
    {
        var cached = await cache.GetAsync<IReadOnlyList<CustomerResponse>>(LookupCache.AllCustomersKey, cancellationToken);
        if (cached is not null)
        {
            return cached;
        }

        var customers = await customerRepository.GetAllAsync(cancellationToken);
        var response = customers.Select(CustomerResponse.From).ToList();

        await cache.SetAsync(LookupCache.AllCustomersKey, response, LookupCache.LookupDuration, cancellationToken);
        return response;
    }

    public async Task<CustomerResponse?> GetByIdAsync(int id, CancellationToken cancellationToken)
    {
        var cacheKey = LookupCache.CustomerKey(id);
        var cached = await cache.GetAsync<CustomerResponse>(cacheKey, cancellationToken);
        if (cached is not null)
        {
            return cached;
        }

        var customer = await customerRepository.GetByIdAsync(id, cancellationToken);
        if (customer is null)
        {
            return null;
        }

        var response = CustomerResponse.From(customer);
        await cache.SetAsync(cacheKey, response, LookupCache.LookupDuration, cancellationToken);
        return response;
    }
}
