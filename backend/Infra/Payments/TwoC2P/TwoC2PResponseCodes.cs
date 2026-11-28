namespace Infra.Payments.TwoC2P;

internal static class TwoC2PResponseCodes
{
    public const string Success = "0000";

    // Used when 2C2P answers without any respCode, so the transaction still gets a reason.
    public const string Unknown = "UNKNOWN";
}
