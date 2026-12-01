namespace Infra.Payments.TwoC2P;

// 2C2P settings from the TwoC2P config section.
public class TwoC2POptions
{
    public const string SectionName = "TwoC2P";

    // Must end with "/".
    public string BaseUrl { get; set; } = string.Empty;
    public string MerchantId { get; set; } = string.Empty;
    public string SecretKey { get; set; } = string.Empty;

    // Browser return page; ?invoiceNo= is appended.
    public string FrontendReturnUrl { get; set; } = string.Empty;

    // Public URL for 2C2P backend notifications.
    public string BackendReturnUrl { get; set; } = string.Empty;

    public int TimeoutSeconds { get; set; } = 30;
}
