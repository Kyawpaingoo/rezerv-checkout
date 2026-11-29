using Application.Checkout;
using Application.CustomerCards;
using Application.Customers;
using Application.Notifications;
using Application.PaymentResults;
using Application.Products;
using Application.Transactions;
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
        services.AddScoped<SavedCardPayment>();
        services.AddScoped<PaymentResultRecorder>();
        services.AddScoped<PaymentInquiryService>();
        services.AddScoped<PaymentNotificationService>();
        services.AddScoped<TransactionService>();

        // TryAdd: a test host can register its own fixed clock first.
        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton<InvoiceNumberGenerator>();

        return services;
    }
}
