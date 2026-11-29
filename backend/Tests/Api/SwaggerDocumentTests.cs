using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.OpenApi;
using Swashbuckle.AspNetCore.Swagger;
using Tests.Checkout;

namespace Tests.Api;

// The brief asks for Swagger with request/response examples, including the Idempotency-Key header.
// Reads the generated OpenAPI document directly (Swagger UI is only served in Development). Needs Docker.
public class SwaggerDocumentTests(CheckoutApiFixture fixture) : IClassFixture<CheckoutApiFixture>
{
    [Fact]
    public async Task Checkout_DocumentsTheIdempotencyKeyHeaderWithAnExample()
    {
        var document = await GetDocumentAsync();

        var checkout = document.GetProperty("paths").GetProperty("/api/checkout").GetProperty("post");
        var header = checkout.GetProperty("parameters").EnumerateArray()
            .Single(p => p.GetProperty("name").GetString() == "Idempotency-Key");

        Assert.Equal("header", header.GetProperty("in").GetString());
        Assert.True(header.GetProperty("required").GetBoolean());
        Assert.True(Guid.TryParse(header.GetProperty("example").GetString(), out _));
        Assert.False(string.IsNullOrWhiteSpace(header.GetProperty("description").GetString()));
    }

    [Theory]
    [InlineData("CheckoutRequest", "customerId")]
    [InlineData("CheckoutRequest", "productId")]
    [InlineData("CheckoutRequest", "customerCardId")]
    [InlineData("CheckoutResponse", "invoiceNo")]
    [InlineData("CheckoutResponse", "redirectUrl")]
    public async Task CheckoutBodies_HaveAnExampleForEveryProperty(string schemaName, string propertyName)
    {
        var document = await GetDocumentAsync();

        var property = Schema(document, schemaName).GetProperty("properties").GetProperty(propertyName);

        Assert.True(property.TryGetProperty("example", out var example));
        Assert.NotEqual(JsonValueKind.Null, example.ValueKind);
    }

    [Fact]
    public async Task CheckoutResponseStatus_ListsEveryStatus()
    {
        // An enum is a $ref, and OpenAPI 3.0 ignores an example placed next to a $ref. Swagger UI
        // builds the example from the enum's values instead.
        var document = await GetDocumentAsync();

        var status = Schema(document, "CheckoutResponse").GetProperty("properties").GetProperty("status");
        Assert.Equal("#/components/schemas/TransactionStatus", status.GetProperty("$ref").GetString());

        var values = Schema(document, "TransactionStatus").GetProperty("enum").EnumerateArray()
            .Select(value => value.GetString());
        Assert.Equal(["Pending", "Succeeded", "Failed"], values);
    }

    private static JsonElement Schema(JsonElement document, string name) =>
        document.GetProperty("components").GetProperty("schemas").GetProperty(name);

    private async Task<JsonElement> GetDocumentAsync()
    {
        await using var api = fixture.CreateApi(new FakePaymentGateway());
        var document = api.Services.GetRequiredService<ISwaggerProvider>().GetSwagger("v1");
        var json = await document.SerializeAsJsonAsync(OpenApiSpecVersion.OpenApi3_0);
        return JsonDocument.Parse(json).RootElement.Clone();
    }
}
