namespace Tests.Checkout;

// Clock that always returns the same time.
internal sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
{
    // Returns the fixed time.
    public override DateTimeOffset GetUtcNow() => utcNow;
}
