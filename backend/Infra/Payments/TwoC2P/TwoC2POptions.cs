namespace Infra.Payments.TwoC2P;

public class TwoC2POptions
{
    public const string SectionName = "TwoC2P";

    // Must end with "/" (e.g. https://sandbox-pgw.2c2p.com/payment/4.3/), otherwise HttpClient
    // drops the "4.3" segment when it combines the base address with "paymentToken".
    public string BaseUrl { get; set; } = string.Empty;
    public string MerchantId { get; set; } = string.Empty;
    public string SecretKey { get; set; } = string.Empty;

    // Browser return page; the gateway adds ?invoiceNo=... so the page knows which payment to show.
    public string FrontendReturnUrl { get; set; } = string.Empty;

    // Server-to-server notification URL; must be publicly reachable (ngrok / Cloudflare Tunnel locally).
    public string BackendReturnUrl { get; set; } = string.Empty;

    public int TimeoutSeconds { get; set; } = 30;
}
