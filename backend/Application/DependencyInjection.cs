using Application.CustomerCards;
using Application.Customers;
using Application.Products;
using Microsoft.Extensions.DependencyInjection;

namespace Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddScoped<CustomerService>();
        services.AddScoped<ProductService>();
        services.AddScoped<CustomerCardService>();

        return services;
    }
}
