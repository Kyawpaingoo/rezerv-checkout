using Application.Payments;

namespace Infra.Payments.TwoC2P;

internal static class TwoC2PResponseCodes
{
    public const string Success = "0000";

    // Payment result codes that are not final yet: the bank is still processing.
    public const string Pending = "0001";
    public const string InProgress = "2001";

    // Payment Inquiry codes for "2C2P has no payment for this invoice (yet)": the customer is still on the
    // hosted page, or 2C2P hasn't recorded the payment. The outcome is unknown, not failed.
    public const string TransactionNotFound = "2002";
    public const string InquiryRecordNotFound = "4071";
    public const string TransactionDoesNotExist = "4140";

    // Do Payment: send the browser to the 3-D Secure page. Do Payment's other answers, including
    // 2000 ("completed"), don't say whether the card was paid; Payment Inquiry does.
    public const string RedirectRequired = "1001";

    // Used when 2C2P answers without any respCode, so the transaction still gets a reason.
    public const string Unknown = "UNKNOWN";

    // For a payment result (notification or Payment Inquiry).
    public static PaymentOutcome ToOutcome(string respCode) => respCode switch
    {
        Success => PaymentOutcome.Succeeded,
        Pending or InProgress => PaymentOutcome.Pending,
        TransactionNotFound or InquiryRecordNotFound or TransactionDoesNotExist => PaymentOutcome.Pending,
        _ => PaymentOutcome.Failed
    };
}
