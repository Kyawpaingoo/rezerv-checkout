using Application.Payments;

namespace Infra.Payments.TwoC2P;

// 2C2P response codes used by the gateway.
internal static class TwoC2PResponseCodes
{
    public const string Success = "0000";

    // Not final yet.
    public const string Pending = "0001";
    public const string InProgress = "2001";

    // No payment recorded yet: treated as Pending.
    public const string TransactionNotFound = "2002";
    public const string InquiryRecordNotFound = "4071";
    public const string TransactionDoesNotExist = "4140";

    // Do Payment: 3-D Secure redirect required.
    public const string RedirectRequired = "1001";

    // Used when 2C2P sends no respCode.
    public const string Unknown = "UNKNOWN";

    // Maps a response code to a payment outcome.
    public static PaymentOutcome ToOutcome(string respCode) => respCode switch
    {
        Success => PaymentOutcome.Succeeded,
        Pending or InProgress => PaymentOutcome.Pending,
        TransactionNotFound or InquiryRecordNotFound or TransactionDoesNotExist => PaymentOutcome.Pending,
        _ => PaymentOutcome.Failed
    };
}
