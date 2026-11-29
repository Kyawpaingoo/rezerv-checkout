using Application.Checkout;
using Application.CustomerCards;
using Application.Customers;
using Application.Products;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddScoped<CustomerService>();
        services.AddScoped<ProductService>();
        services.AddScoped<CustomerCardService>();
        services.AddScoped<CheckoutService>();

        // TryAdd: a test host can register its own fixed clock first.
        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton<InvoiceNumberGenerator>();

        return services;
    }
}
