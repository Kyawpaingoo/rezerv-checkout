using Application.Payments;
using Infra.Payments.TwoC2P;

namespace Tests.Payments.TwoC2P;

public class TwoC2PResponseCodesTests
{
    [Theory]
    [InlineData("0000", PaymentOutcome.Succeeded)]
    // Not final yet: the bank is still processing.
    [InlineData("0001", PaymentOutcome.Pending)]
    [InlineData("2001", PaymentOutcome.Pending)]
    // 2C2P has no payment for the invoice yet (customer still on the hosted page): unknown, not failed.
    [InlineData("2002", PaymentOutcome.Pending)]
    [InlineData("4071", PaymentOutcome.Pending)]
    [InlineData("4140", PaymentOutcome.Pending)]
    // Cancelled on the hosted page, declined, or any other code: final failure.
    [InlineData("0003", PaymentOutcome.Failed)]
    [InlineData("4005", PaymentOutcome.Failed)]
    [InlineData("9999", PaymentOutcome.Failed)]
    public void ToOutcome_MapsThePaymentResultCode(string respCode, PaymentOutcome expected)
    {
        Assert.Equal(expected, TwoC2PResponseCodes.ToOutcome(respCode));
    }
}
