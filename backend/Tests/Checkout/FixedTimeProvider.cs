namespace Tests.Checkout;

// A clock that always returns the same instant, so time-based values are predictable in tests.
internal sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
{
    public override DateTimeOffset GetUtcNow() => utcNow;
}
