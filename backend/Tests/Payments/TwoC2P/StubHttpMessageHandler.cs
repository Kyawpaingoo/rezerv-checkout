namespace Tests.Payments.TwoC2P;

// Stands in for the 2C2P server: records the request and returns whatever the test supplies.
internal sealed class StubHttpMessageHandler(
    Func<CancellationToken, Task<HttpResponseMessage>> respond) : HttpMessageHandler
{
    public Uri? LastRequestUri { get; private set; }
    public string LastRequestBody { get; private set; } = string.Empty;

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
