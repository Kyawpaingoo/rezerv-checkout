using Application.Abstractions;
using Application.Payments;

namespace Tests.Checkout;

// Stands in for 2C2P. Counts calls thread-safely so the concurrency tests can assert "exactly one call".
internal sealed class FakePaymentGateway : IPaymentGateway
{
    public const string Name = "FakeProvider";
    public const string PaymentToken = "fake-payment-token";

    private int callCount;

    public string ProviderName => Name;

    public int CallCount => Volatile.Read(ref callCount);

    public PaymentSessionRequest? LastRequest { get; private set; }

    // Keeps the first request "inside 2C2P" long enough for parallel duplicates to arrive meanwhile.
    public TimeSpan Delay { get; init; } = TimeSpan.Zero;

    // Null means a successful Payment Token response.
    public PaymentSessionResult? ResultToReturn { get; set; }

    public Exception? ExceptionToThrow { get; set; }

    public static string RedirectUrlFor(string invoiceNo) => $"https://payment.test/{invoiceNo}";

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
