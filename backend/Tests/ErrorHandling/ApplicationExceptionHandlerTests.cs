using System.Text.Json;
using Api.ErrorHandling;
using Application.Checkout;
using Application.Payments;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Tests.ErrorHandling;

// Unit tests for ApplicationExceptionHandler.
public class ApplicationExceptionHandlerTests
{
    private const string ProblemJsonContentType = "application/problem+json";

    // Validation error returns 400 with its message.
    [Fact]
    public async Task CheckoutValidationException_Returns400WithTheMessageAsDetail()
    {
        var (handled, context) = await HandleAsync(new CheckoutValidationException("Product 99 does not exist."));

        Assert.True(handled);
        Assert.Equal(StatusCodes.Status400BadRequest, context.Response.StatusCode);
        Assert.StartsWith(ProblemJsonContentType, context.Response.ContentType);

        var body = await ReadBodyAsync(context);
        Assert.Equal(400, body.GetProperty("status").GetInt32());
        Assert.Equal("Invalid checkout request", body.GetProperty("title").GetString());
        Assert.Equal("Product 99 does not exist.", body.GetProperty("detail").GetString());
        Assert.True(body.TryGetProperty("traceId", out _));
    }

    // In-progress returns 409.
    [Fact]
    public async Task CheckoutInProgressException_Returns409()
    {
        var (handled, context) = await HandleAsync(new CheckoutInProgressException());

        Assert.True(handled);
        Assert.Equal(StatusCodes.Status409Conflict, context.Response.StatusCode);
        Assert.Equal("Checkout in progress", (await ReadBodyAsync(context)).GetProperty("title").GetString());
    }

    // Gateway error returns 502 without internals.
    [Fact]
    public async Task PaymentGatewayException_Returns502WithoutTheInternalMessage()
    {
        var (handled, context) = await HandleAsync(new PaymentGatewayException("2C2P returned HTTP 500"));

        Assert.True(handled);
        Assert.Equal(StatusCodes.Status502BadGateway, context.Response.StatusCode);

        var detail = (await ReadBodyAsync(context)).GetProperty("detail").GetString();
        Assert.DoesNotContain("2C2P returned HTTP 500", detail);
    }

    // Notification error returns 400 without internals.
    [Fact]
    public async Task PaymentNotificationException_Returns400WithoutTheInternalMessage()
    {
        var (handled, context) = await HandleAsync(new PaymentNotificationException("JWT signature invalid"));

        Assert.True(handled);
        Assert.Equal(StatusCodes.Status400BadRequest, context.Response.StatusCode);

        var body = await ReadBodyAsync(context);
        Assert.Equal("Invalid notification", body.GetProperty("title").GetString());
        Assert.DoesNotContain("JWT signature invalid", body.GetProperty("detail").GetString());
    }

    // Other exceptions are not handled.
    [Fact]
    public async Task OtherException_IsLeftToTheDefault500Handler()
    {
        var (handled, context) = await HandleAsync(new InvalidOperationException("bug"));

        Assert.False(handled);
        Assert.Equal(0, context.Response.Body.Length);
    }

    // Runs the handler for an exception.
    private static async Task<(bool Handled, HttpContext Context)> HandleAsync(Exception exception)
    {
        var services = new ServiceCollection()
            .AddLogging()
            .AddProblemDetails()
            .BuildServiceProvider();

        var context = new DefaultHttpContext { RequestServices = services };
        context.Response.Body = new MemoryStream();

        var handler = new ApplicationExceptionHandler(
            services.GetRequiredService<IProblemDetailsService>(),
            services.GetRequiredService<ILogger<ApplicationExceptionHandler>>());

        var handled = await handler.TryHandleAsync(context, exception, CancellationToken.None);
        return (handled, context);
    }

    // Reads the response body as JSON.
    private static async Task<JsonElement> ReadBodyAsync(HttpContext context)
    {
        context.Response.Body.Position = 0;
        using var document = await JsonDocument.ParseAsync(context.Response.Body);
        return document.RootElement.Clone();
    }
}
