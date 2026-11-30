using Application.Abstractions.IServices;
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
        services.AddScoped<ICustomerService, CustomerService>();
        services.AddScoped<IProductService, ProductService>();
        services.AddScoped<ICustomerCardService, CustomerCardService>();
        services.AddScoped<ICheckoutService, CheckoutService>();
        services.AddScoped<ISavedCardPayment, SavedCardPayment>();
        services.AddScoped<IPaymentResultRecorder, PaymentResultRecorder>();
        services.AddScoped<IPaymentInquiryService, PaymentInquiryService>();
        services.AddScoped<IPaymentNotificationService, PaymentNotificationService>();
        services.AddScoped<ITransactionService, TransactionService>();

        // TryAdd: a test host can register its own fixed clock first.
        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton<InvoiceNumberGenerator>();

        return services;
    }
}
