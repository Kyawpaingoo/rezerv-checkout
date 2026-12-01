using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.OpenApi;
using Swashbuckle.AspNetCore.Swagger;
using Tests.Checkout;

namespace Tests.Api;

// Checks the generated OpenAPI document has the expected examples (needs Docker).
public class SwaggerDocumentTests(CheckoutApiFixture fixture) : IClassFixture<CheckoutApiFixture>
{
    // Idempotency-Key header is documented with an example.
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

    // Checkout bodies have examples.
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

    // Status enum lists every value.
    [Fact]
    public async Task CheckoutResponseStatus_ListsEveryStatus()
    {
        // Enums are $refs, so check the enum values instead of an example.
        var document = await GetDocumentAsync();

        var status = Schema(document, "CheckoutResponse").GetProperty("properties").GetProperty("status");
        Assert.Equal("#/components/schemas/TransactionStatus", status.GetProperty("$ref").GetString());

        var values = Schema(document, "TransactionStatus").GetProperty("enum").EnumerateArray()
            .Select(value => value.GetString());
        Assert.Equal(["Pending", "Succeeded", "Failed"], values);
    }

    // Gets a schema by name.
    private static JsonElement Schema(JsonElement document, string name) =>
        document.GetProperty("components").GetProperty("schemas").GetProperty(name);

    // Generates the OpenAPI document as JSON.
    private async Task<JsonElement> GetDocumentAsync()
    {
        await using var api = fixture.CreateApi(new FakePaymentGateway());
        var document = api.Services.GetRequiredService<ISwaggerProvider>().GetSwagger("v1");
        var json = await document.SerializeAsJsonAsync(OpenApiSpecVersion.OpenApi3_0);
        return JsonDocument.Parse(json).RootElement.Clone();
    }
}
