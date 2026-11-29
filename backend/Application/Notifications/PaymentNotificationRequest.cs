namespace Application.Notifications;

/// <summary>Body that 2C2P POSTs to backendReturnUrl.</summary>
public record PaymentNotificationRequest
{
    /// <summary>JWT signed by 2C2P with the merchant secret key (HS256).</summary>
    /// <example>eyJhbGciOiJIUzI1NiIsInR5cCI6IkpXVCJ9.eyJpbnZvaWNlTm8iOiJJTlYyMDI2MTEyOTA4MDAwMDEyMzQ1NiIsInJlc3BDb2RlIjoiMDAwMCJ9.signature</example>
    public required string Payload { get; init; }
}
