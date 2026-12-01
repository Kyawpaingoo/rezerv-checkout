using Application.Abstractions.IServices;
using Application.Payments;

namespace Tests.Checkout;

// Fake 2C2P gateway that returns configured results and counts calls.
internal sealed class FakePaymentGateway : IPaymentGateway
{
    public const string Name = "FakeProvider";
    public const string PaymentToken = "fake-payment-token";

    private int callCount;
    private int savedCardCallCount;
    private int inquiryCallCount;

    public string ProviderName => Name;

    // Payment Token calls.
    public int CallCount => Volatile.Read(ref callCount);

    // Do Payment calls.
    public int SavedCardCallCount => Volatile.Read(ref savedCardCallCount);

    // Payment Inquiry calls.
    public int InquiryCallCount => Volatile.Read(ref inquiryCallCount);

    public SavedCardPaymentRequest? LastSavedCardRequest { get; private set; }

    // Null means Do Payment answers 2000.
    public SavedCardPaymentResult? SavedCardResultToReturn { get; set; }

    public Exception? SavedCardExceptionToThrow { get; set; }

    // Builds the Inquiry answer per invoice; null makes Inquiry fail.
    public Func<string, PaymentResult>? InquiryResultFor { get; set; }

    public PaymentSessionRequest? LastRequest { get; private set; }

    // Delay to simulate a slow Payment Token call.
    public TimeSpan Delay { get; init; } = TimeSpan.Zero;

    // Null means a successful Payment Token response.
    public PaymentSessionResult? ResultToReturn { get; set; }

    public Exception? ExceptionToThrow { get; set; }

    // Result to read; null rejects the signature.
    public PaymentResult? PaymentResultToRead { get; set; }

    // Fake hosted-page URL for an invoice.
    public static string RedirectUrlFor(string invoiceNo) => $"https://payment.test/{invoiceNo}";

    // Returns the configured notification result or throws.
    public Task<PaymentResult> ReadPaymentResultAsync(string payload, CancellationToken ct) =>
        PaymentResultToRead is null
            ? throw new PaymentNotificationException("Signature rejected by the fake gateway.")
            : Task.FromResult(PaymentResultToRead);

    // Returns a fake method name.
    public string GetPaymentMethodName(string channelCode) => $"Fake {channelCode}";

    // Fakes Do Payment.
    public Task<SavedCardPaymentResult> PaySavedCardAsync(SavedCardPaymentRequest request, CancellationToken ct)
    {
        Interlocked.Increment(ref savedCardCallCount);
        LastSavedCardRequest = request;

        if (SavedCardExceptionToThrow is not null)
        {
            throw SavedCardExceptionToThrow;
        }

        return Task.FromResult(SavedCardResultToReturn ?? new SavedCardPaymentResult(
            "2000", "Transaction is completed, please do payment inquiry request for full payment information.", null));
    }

    // Fakes Payment Inquiry.
    public Task<PaymentResult> InquireAsync(string invoiceNo, CancellationToken ct)
    {
        Interlocked.Increment(ref inquiryCallCount);

        return InquiryResultFor is null
            ? throw new PaymentGatewayException("Payment Inquiry unavailable in the fake gateway.")
            : Task.FromResult(InquiryResultFor(invoiceNo));
    }

    // Fakes the Payment Token call.
    public async Task<PaymentSessionResult> CreatePaymentSessionAsync(
        PaymentSessionRequest request, CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref callCount);
        LastRequest = request;

        if (Delay > TimeSpan.Zero)
        {
            await Task.Delay(Delay, cancellationToken);
        }

        if (ExceptionToThrow is not null)
        {
            throw ExceptionToThrow;
        }

        return ResultToReturn ?? new PaymentSessionResult(
            IsSuccess: true, PaymentToken, RedirectUrlFor(request.InvoiceNo), "0000", "Success");
    }
}
