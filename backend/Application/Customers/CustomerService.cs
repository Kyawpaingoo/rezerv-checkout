using Application.Abstractions.IRepository;
using Application.Abstractions.IServices;

namespace Application.Customers;

// Reads customers, cached in Redis.
public class CustomerService : ICustomerService
{
    private readonly ICustomerRepository _customerRepository;
    private readonly ICacheService _cache;

    public CustomerService(
        ICustomerRepository customerRepository,
        ICacheService cache)
    {
        _customerRepository = customerRepository;
        _cache = cache;
    }

    // Lists all customers.
    public async Task<IReadOnlyList<CustomerResponse>> GetAllAsync(CancellationToken cancellationToken)
    {
        var cached = await _cache.GetAsync<IReadOnlyList<CustomerResponse>>(LookupCache.AllCustomersKey, cancellationToken);
        if (cached is not null)
        {
            return cached;
        }

        var customers = await _customerRepository.GetAllAsync(cancellationToken);
        var response = customers.Select(CustomerResponse.From).ToList();

        await _cache.SetAsync(LookupCache.AllCustomersKey, response, LookupCache.LookupDuration, cancellationToken);
        return response;
    }

    // Gets a customer by id, or null.
    public async Task<CustomerResponse?> GetByIdAsync(int id, CancellationToken cancellationToken)
    {
        var cacheKey = LookupCache.CustomerKey(id);
        var cached = await _cache.GetAsync<CustomerResponse>(cacheKey, cancellationToken);
        if (cached is not null)
        {
            return cached;
        }

        var customer = await _customerRepository.GetByIdAsync(id, cancellationToken);
        if (customer is null)
        {
            return null;
        }

        var response = CustomerResponse.From(customer);
        await _cache.SetAsync(cacheKey, response, LookupCache.LookupDuration, cancellationToken);
        return response;
    }
}
