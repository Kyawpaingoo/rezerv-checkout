using System.Globalization;
using System.Security.Cryptography;

namespace Application.Checkout;

// Generates invoice numbers like INV20261128051934042317.
public class InvoiceNumberGenerator
{
    private const string Prefix = "INV";
    private const string TimestampFormat = "yyyyMMddHHmmss";
    private const int RandomPartUpperBound = 1_000_000;   // six digits: 000000-999999
    private const string RandomPartFormat = "D6";

    private readonly TimeProvider _timeProvider;

    public InvoiceNumberGenerator(TimeProvider timeProvider)
    {
        _timeProvider = timeProvider;
    }

    // Returns a new invoice number.
    public string Generate()
    {
        // InvariantCulture keeps the Gregorian calendar.
        var timestamp = _timeProvider.GetUtcNow().ToString(TimestampFormat, CultureInfo.InvariantCulture);

        // Cryptographic random so invoice numbers are hard to guess.
        var randomPart = RandomNumberGenerator.GetInt32(RandomPartUpperBound)
            .ToString(RandomPartFormat, CultureInfo.InvariantCulture);

        return $"{Prefix}{timestamp}{randomPart}";
    }
}
