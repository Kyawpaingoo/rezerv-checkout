namespace Infra.Payments.TwoC2P;

// Display names for 2C2P channel codes.
internal static class TwoC2PPaymentChannels
{
    private static readonly Dictionary<string, string> Names = new(StringComparer.OrdinalIgnoreCase)
    {
        // Cards
        ["CC"] = "Credit / debit card",
        ["VI"] = "Visa",
        ["MA"] = "Mastercard",
        ["JC"] = "JCB",
        ["AM"] = "American Express",
        ["UP"] = "UnionPay",
        ["CP"] = "UnionPay",
        ["DI"] = "Discover",
        ["DN"] = "Diners Club",
        ["IPP"] = "Card instalments",

        // Singapore QR and wallets
        ["PNQR"] = "PayNow",
        ["PN"] = "PayNow",
        ["GRAB"] = "GrabPay",
        ["GP"] = "GrabPay",
        ["SHPPAY"] = "ShopeePay",
        ["SH"] = "ShopeePay",
        ["ALIPAY"] = "Alipay",
        ["AL"] = "Alipay",
        ["WECHAT"] = "WeChat Pay",
        ["WC"] = "WeChat Pay",
        ["DBSPAYLAH"] = "DBS PayLah!",
        ["DP"] = "DBS PayLah!",
        ["ATOME"] = "Atome",
        ["AO"] = "Atome",
    };

    // Returns the display name, or the code itself if unknown.
    public static string GetName(string channelCode) =>
        Names.TryGetValue(channelCode, out var name) ? name : channelCode;
}
