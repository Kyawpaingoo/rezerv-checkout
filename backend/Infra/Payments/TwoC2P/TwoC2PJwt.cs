using System.Text;
using System.Text.Json;
using Application.Payments;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Infra.Payments.TwoC2P;

// Signs and verifies 2C2P JWT payloads (HS256).
internal sealed class TwoC2PJwt
{
    private readonly JsonWebTokenHandler handler = new();
    private readonly SigningCredentials signingCredentials;
    private readonly TokenValidationParameters validationParameters;

    public TwoC2PJwt(IOptions<TwoC2POptions> options)
    {
        // The secret key's UTF-8 bytes are the HMAC key (not hex-decoded).
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(options.Value.SecretKey));
        signingCredentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        validationParameters = new TokenValidationParameters
        {
            IssuerSigningKey = key,
            // Accept HS256 only.
            ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
            // 2C2P tokens have no iss, aud or exp; only the signature is checked.
            ValidateIssuer = false,
            ValidateAudience = false,
            ValidateLifetime = false,
            RequireExpirationTime = false
        };
    }

    // Serializes and signs a payload.
    public string Sign<T>(T payload)
    {
        var json = JsonSerializer.Serialize(payload, TwoC2PJson.Options);
        return handler.CreateToken(json, signingCredentials);
    }

    // Verifies a token and deserializes its payload.
    public async Task<T> ReadAsync<T>(string token)
    {
        var result = await handler.ValidateTokenAsync(token, validationParameters);
        if (!result.IsValid)
        {
            throw new PaymentGatewayException("2C2P response signature is invalid.", result.Exception);
        }

        var payloadJson = Base64UrlEncoder.Decode(((JsonWebToken)result.SecurityToken).EncodedPayload);
        return JsonSerializer.Deserialize<T>(payloadJson, TwoC2PJson.Options)
            ?? throw new PaymentGatewayException("2C2P response payload is empty.");
    }
}
