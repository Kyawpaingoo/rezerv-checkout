using Application.Payments;
using Infra.Payments.TwoC2P;

namespace Tests.Payments.TwoC2P;

// Unit tests for TwoC2PResponseCodes.
public class TwoC2PResponseCodesTests
{
    // Response codes map to the right outcome.
    [Theory]
    [InlineData("0000", PaymentOutcome.Succeeded)]
    // Not final yet.
    [InlineData("0001", PaymentOutcome.Pending)]
    [InlineData("2001", PaymentOutcome.Pending)]
    // No payment yet: treated as Pending.
    [InlineData("2002", PaymentOutcome.Pending)]
    [InlineData("4071", PaymentOutcome.Pending)]
    [InlineData("4140", PaymentOutcome.Pending)]
    // Any other code is a failure.
    [InlineData("0003", PaymentOutcome.Failed)]
    [InlineData("4005", PaymentOutcome.Failed)]
    [InlineData("9999", PaymentOutcome.Failed)]
    public void ToOutcome_MapsThePaymentResultCode(string respCode, PaymentOutcome expected)
    {
        Assert.Equal(expected, TwoC2PResponseCodes.ToOutcome(respCode));
    }
}
