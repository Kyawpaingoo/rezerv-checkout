namespace Application;

// Cache keys and lifetime for the read-heavy lookups (customers, products, saved cards).
public static class LookupCache
{
    // Customers and products are seed data and never change while the app runs.
    public static readonly TimeSpan LookupDuration = TimeSpan.FromHours(1);

    // Saved cards change: their key is removed when a new card is saved. This short lifetime only
    // limits how long a stale list can last if that removal ever fails.
    public static readonly TimeSpan CardsDuration = TimeSpan.FromMinutes(5);

    public const string AllCustomersKey = "customers:all";
    public const string AllProductsKey = "products:all";

    public static string CustomerKey(int id) => $"customers:{id}";

    public static string ProductKey(int id) => $"products:{id}";

    public static string CustomerCardsKey(int customerId) => $"customers:{customerId}:cards";
}
