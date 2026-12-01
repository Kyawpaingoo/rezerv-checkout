using System.Globalization;
using Application.Checkout;

namespace Tests.Checkout;

// Unit tests for InvoiceNumberGenerator.
public class InvoiceNumberGeneratorTests
{
    private static readonly DateTimeOffset FixedUtcNow = new(2026, 11, 28, 5, 19, 34, TimeSpan.Zero);

    private readonly InvoiceNumberGenerator generator = new(new FixedTimeProvider(FixedUtcNow));

    // Starts with INV and the UTC timestamp.
    [Fact]
    public void Generate_StartsWithPrefixAndUtcTimestamp()
    {
        var invoiceNo = generator.Generate();

        Assert.StartsWith("INV20261128051934", invoiceNo);
    }

    // Is alphanumeric and within 2C2P's limit.
    [Fact]
    public void Generate_IsAlphanumericAndFitsThe2C2PLimit()
    {
        var invoiceNo = generator.Generate();

        // INV + 14 timestamp digits + 6 random digits.
        Assert.Matches("^INV[0-9]{20}$", invoiceNo);
        Assert.True(invoiceNo.Length <= 50);
    }

    // Random part varies within one second.
    [Fact]
    public void Generate_InTheSameSecond_VariesTheRandomPart()
    {
        // Same fixed clock for every call, so only the random digits can differ.
        var invoiceNumbers = Enumerable.Range(0, 20).Select(_ => generator.Generate()).ToList();

        Assert.True(invoiceNumbers.Distinct().Count() > 1);
    }

    // Uses the Gregorian year in any culture.
    [Fact]
    public void Generate_UsesTheGregorianYearWhateverTheCurrentCulture()
    {
        var originalCulture = CultureInfo.CurrentCulture;
        try
        {
            // th-TH uses the Buddhist calendar.
            CultureInfo.CurrentCulture = new CultureInfo("th-TH");

            Assert.StartsWith("INV2026", generator.Generate());
        }
        finally
        {
            CultureInfo.CurrentCulture = originalCulture;
        }
    }
}
