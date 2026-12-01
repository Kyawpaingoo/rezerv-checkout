namespace Application;

// Cache keys and lifetimes for customers, products and saved cards.
public static class LookupCache
{
    // Customers and products are static seed data.
    public static readonly TimeSpan LookupDuration = TimeSpan.FromHours(1);

    // Short lifetime in case cache removal fails.
    public static readonly TimeSpan CardsDuration = TimeSpan.FromMinutes(5);

    public const string AllCustomersKey = "customers:all";
    public const string AllProductsKey = "products:all";

    // Cache key for one customer.
    public static string CustomerKey(int id) => $"customers:{id}";

    // Cache key for one product.
    public static string ProductKey(int id) => $"products:{id}";

    // Cache key for a customer's saved cards.
    public static string CustomerCardsKey(int customerId) => $"customers:{customerId}:cards";
}
