using System.Globalization;
using System.Security.Cryptography;

namespace Application.Checkout;

// Creates the invoiceNo before the transaction is saved, because it is signed into the 2C2P
// Payment Token JWT. Format: INV + UTC yyyyMMddHHmmss + 6 random digits, e.g. INV20261128051934042317
// (23 alphanumeric characters; 2C2P allows 50). The unique index on transaction.invoice_no catches
// the rare case of two checkouts in the same second drawing the same digits.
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

    public string Generate()
    {
        // InvariantCulture keeps the Gregorian calendar; under e.g. th-TH the year would print as 2569.
        var timestamp = _timeProvider.GetUtcNow().ToString(TimestampFormat, CultureInfo.InvariantCulture);

        // Cryptographic random rather than Random.Shared: the result page looks a payment up by
        // invoiceNo, so the number should not be guessable from the time alone.
        var randomPart = RandomNumberGenerator.GetInt32(RandomPartUpperBound)
            .ToString(RandomPartFormat, CultureInfo.InvariantCulture);

        return $"{Prefix}{timestamp}{randomPart}";
    }
}
