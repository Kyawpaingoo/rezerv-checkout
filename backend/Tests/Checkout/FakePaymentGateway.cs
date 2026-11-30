using Application.Abstractions.IServices;
using Application.Payments;

namespace Tests.Checkout;

// Stands in for 2C2P. Counts calls thread-safely so the concurrency tests can assert "exactly one call".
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

    // Null means Do Payment answers 2000 (completed, ask Payment Inquiry).
    public SavedCardPaymentResult? SavedCardResultToReturn { get; set; }

    public Exception? SavedCardExceptionToThrow { get; set; }

    // Builds Payment Inquiry's answer for an invoiceNo (checkout generates it, so tests can't know it
    // up front). Null means the inquiry call fails (provider unreachable).
    public Func<string, PaymentResult>? InquiryResultFor { get; set; }

    public PaymentSessionRequest? LastRequest { get; private set; }

    // Keeps the first request "inside 2C2P" long enough for parallel duplicates to arrive meanwhile.
    public TimeSpan Delay { get; init; } = TimeSpan.Zero;

    // Null means a successful Payment Token response.
    public PaymentSessionResult? ResultToReturn { get; set; }

    public Exception? ExceptionToThrow { get; set; }

    // What ReadPaymentResultAsync returns; null means the payload's signature is rejected.
    public PaymentResult? PaymentResultToRead { get; set; }

    public static string RedirectUrlFor(string invoiceNo) => $"https://payment.test/{invoiceNo}";

    public Task<PaymentResult> ReadPaymentResultAsync(string payload, CancellationToken ct) =>
        PaymentResultToRead is null
            ? throw new PaymentNotificationException("Signature rejected by the fake gateway.")
            : Task.FromResult(PaymentResultToRead);

    public string GetPaymentMethodName(string channelCode) => $"Fake {channelCode}";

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

    public Task<PaymentResult> InquireAsync(string invoiceNo, CancellationToken ct)
    {
        Interlocked.Increment(ref inquiryCallCount);

        return InquiryResultFor is null
            ? throw new PaymentGatewayException("Payment Inquiry unavailable in the fake gateway.")
            : Task.FromResult(InquiryResultFor(invoiceNo));
    }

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
