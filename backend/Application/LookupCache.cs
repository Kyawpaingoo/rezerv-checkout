namespace Application;

// Cache keys and lifetime for the read-heavy lookups (customers, products).
public static class LookupCache
{
    // Seed data does not change while the app runs, so a fixed lifetime is enough.
    public static readonly TimeSpan Duration = TimeSpan.FromMinutes(10);

    public const string AllCustomersKey = "customers:all";
    public const string AllProductsKey = "products:all";

    public static string CustomerKey(int id) => $"customers:{id}";

    public static string ProductKey(int id) => $"products:{id}";
}
