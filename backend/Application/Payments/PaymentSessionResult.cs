namespace Application.Payments;

// RedirectUrl is the hosted payment page. RespCode and RespDesc are saved on the transaction.
public record PaymentSessionResult(
    bool IsSuccess,
    string? PaymentToken,
    string? RedirectUrl,
    string RespCode,
    string RespDesc);
