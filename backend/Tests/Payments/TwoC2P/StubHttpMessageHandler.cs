namespace Tests.Payments.TwoC2P;

// Fake HTTP handler that records the request and returns a test response.
internal sealed class StubHttpMessageHandler(
    Func<CancellationToken, Task<HttpResponseMessage>> respond) : HttpMessageHandler
{
    public Uri? LastRequestUri { get; private set; }
    public string LastRequestBody { get; private set; } = string.Empty;

    // Records the request and returns the stub response.
    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request, CancellationToken cancellationToken)
    {
        LastRequestUri = request.RequestUri;
        LastRequestBody = request.Content is null
            ? string.Empty
            : await request.Content.ReadAsStringAsync(cancellationToken);

        return await respond(cancellationToken);
    }
}
