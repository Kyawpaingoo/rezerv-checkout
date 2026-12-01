using Application.Abstractions.IRepository;
using Application.Abstractions.IServices;

namespace Application.CustomerCards;

// Reads customers' saved cards, cached in Redis.
public class CustomerCardService : ICustomerCardService
{
    private readonly ICustomerRepository _customerRepository;
    private readonly ICustomerCardRepository _customerCardRepository;
    private readonly ICacheService _cache;

    public CustomerCardService(
        ICustomerRepository customerRepository,
        ICustomerCardRepository customerCardRepository,
        ICacheService cache)
    {
        _customerRepository = customerRepository;
        _customerCardRepository = customerCardRepository;
        _cache = cache;
    }

    // Lists a customer's saved cards, or null if the customer does not exist.
    public async Task<IReadOnlyList<CustomerCardResponse>?> GetByCustomerIdAsync(int customerId, CancellationToken cancellationToken)
    {
        var cacheKey = LookupCache.CustomerCardsKey(customerId);
        var cached = await _cache.GetAsync<IReadOnlyList<CustomerCardResponse>>(cacheKey, cancellationToken);
        if (cached is not null)
        {
            return cached;
        }

        var customer = await _customerRepository.GetByIdAsync(customerId, cancellationToken);
        if (customer is null)
        {
            return null;
        }

        var cards = await _customerCardRepository.GetByCustomerIdAsync(customerId, cancellationToken);
        var response = cards.Select(CustomerCardResponse.From).ToList();

        // Cache even an empty list; it is cleared when a card is saved.
        await _cache.SetAsync(cacheKey, response, LookupCache.CardsDuration, cancellationToken);
        return response;
    }
}
