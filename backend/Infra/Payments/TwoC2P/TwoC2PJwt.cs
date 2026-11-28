using System.Text;
using System.Text.Json;
using Application.Payments;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Infra.Payments.TwoC2P;

// Signs 2C2P request payloads and verifies 2C2P response payloads (HS256 with the merchant secret).
internal sealed class TwoC2PJwt
{
    private readonly JsonWebTokenHandler handler = new();
    private readonly SigningCredentials signingCredentials;
    private readonly TokenValidationParameters validationParameters;

    public TwoC2PJwt(IOptions<TwoC2POptions> options)
    {
        // 2C2P uses the secret key's characters as the HMAC key; it is not hex-decoded.
        // (Checked against the sample token in the 2C2P JWT docs.)
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(options.Value.SecretKey));
        signingCredentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        validationParameters = new TokenValidationParameters
        {
            IssuerSigningKey = key,
            // Only HS256 is accepted, so a token with "alg": "none" or another algorithm is rejected.
            ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
            // 2C2P tokens carry no iss, aud or exp claims; the signature is what proves they are genuine.
            ValidateIssuer = false,
            ValidateAudience = false,
            ValidateLifetime = false,
            RequireExpirationTime = false
        };
    }

    public string Sign<T>(T payload)
    {
        var json = JsonSerializer.Serialize(payload, TwoC2PJson.Options);
        return handler.CreateToken(json, signingCredentials);
    }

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
