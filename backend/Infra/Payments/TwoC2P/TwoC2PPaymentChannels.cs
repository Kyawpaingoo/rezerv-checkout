namespace Infra.Payments.TwoC2P;

// Names for the channelCode 2C2P sends in the backend notification and Payment Inquiry. For cards it
// is the card scheme (MA, VI, ...); for other methods it can be the scheme or the channel code from
// 2C2P's Payment Channel list, so both appear. Only for display: the raw code is what we store.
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

    // A code we don't know is shown as 2C2P sent it rather than hidden.
    public static string GetName(string channelCode) =>
        Names.TryGetValue(channelCode, out var name) ? name : channelCode;
}
