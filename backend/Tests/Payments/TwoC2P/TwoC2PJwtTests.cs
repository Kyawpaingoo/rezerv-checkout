using System.Text.Json;
using Application.Payments;
using Infra.Payments.TwoC2P;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace Tests.Payments.TwoC2P;

// Unit tests for TwoC2PJwt.
public class TwoC2PJwtTests
{
    // Public sample values from the 2C2P JWT docs.
    private const string DocsSampleSecretKey = "1F4EDB965BBB3094F791A83750FBDCDA3852131CB5218E21E4F42929A1975E60";
    private const string DocsSampleToken =
        "eyJhbGciOiJIUzI1NiIsInR5cCI6IkpXVCJ9." +
        "eyJtZXJjaGFudElEIjoiSlQwMSIsImludm9pY2VObyI6IjE1MjM5NTM2NjEiLCJkZXNjcmlwdGlvbiI6Iml0ZW0gMSIsImFtb3VudCI6MTAwMCwiY3VycmVuY3lDb2RlIjoiU0dEIn0." +
        "ElmhOULUdK63FnriSs2XyhH1LxULoTVIopTUuQ77DvA";

    private const string TestSecretKey = "unit-test-secret-key-not-a-real-credential";

    // Accepts the 2C2P docs sample token.
    [Fact]
    public async Task ReadAsync_AcceptsTheSampleTokenFromThe2C2PDocs()
    {
        // The secret key is used as plain text.
        var jwt = CreateJwt(DocsSampleSecretKey);

        var payload = await jwt.ReadAsync<JsonElement>(DocsSampleToken);

        Assert.Equal("JT01", payload.GetProperty("merchantID").GetString());
        Assert.Equal("SGD", payload.GetProperty("currencyCode").GetString());
    }

    // Sign then read round-trips.
    [Fact]
    public async Task SignThenRead_ReturnsTheOriginalPayload()
    {
        var jwt = CreateJwt(TestSecretKey);
        var original = new PaymentTokenResponse { PaymentToken = "token-123", RespCode = "0000", RespDesc = "Success" };

        var token = jwt.Sign(original);
        var decoded = await jwt.ReadAsync<PaymentTokenResponse>(token);

        Assert.Equal(original, decoded);
    }

    // Rejects a tampered payload.
    [Fact]
    public async Task ReadAsync_RejectsATokenWithAChangedPayload()
    {
        var jwt = CreateJwt(TestSecretKey);
        var parts = jwt.Sign(new PaymentTokenResponse { RespCode = "4005" }).Split('.');
        var forgedPayload = Base64UrlEncoder.Encode("""{"respCode":"0000"}""");

        var tampered = $"{parts[0]}.{forgedPayload}.{parts[2]}";

        await Assert.ThrowsAsync<PaymentGatewayException>(() => jwt.ReadAsync<PaymentTokenResponse>(tampered));
    }

    // Rejects a token signed with another key.
    [Fact]
    public async Task ReadAsync_RejectsATokenSignedWithAnotherKey()
    {
        var token = CreateJwt("another-secret-key-that-is-long-enough-32").Sign(new PaymentTokenResponse { RespCode = "0000" });

        await Assert.ThrowsAsync<PaymentGatewayException>(() => CreateJwt(TestSecretKey).ReadAsync<PaymentTokenResponse>(token));
    }

    // Rejects an unsigned token.
    [Fact]
    public async Task ReadAsync_RejectsAnUnsignedToken()
    {
        var header = Base64UrlEncoder.Encode("""{"alg":"none","typ":"JWT"}""");
        var payload = Base64UrlEncoder.Encode("""{"respCode":"0000"}""");

        await Assert.ThrowsAsync<PaymentGatewayException>(
            () => CreateJwt(TestSecretKey).ReadAsync<PaymentTokenResponse>($"{header}.{payload}."));
    }

    // Creates a TwoC2PJwt with the given secret.
    private static TwoC2PJwt CreateJwt(string secretKey) =>
        new(Options.Create(new TwoC2POptions { SecretKey = secretKey }));
}
