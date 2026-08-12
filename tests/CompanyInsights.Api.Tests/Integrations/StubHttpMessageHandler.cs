namespace CompanyInsights.Api.Tests.Integrations;

/// <summary>
/// An <see cref="HttpMessageHandler"/> that answers from a delegate instead of the network, so a
/// test can script an exact wire response and inspect what was sent to get it.
/// </summary>
/// <remarks>
/// Scripting responses at the handler is what lets the HTTP client tests cover status codes and
/// malformed bodies, neither of which a mocked <c>IKvkClient</c> could reach: those live below the
/// interface, in the code being tested.
/// </remarks>
internal sealed class StubHttpMessageHandler : HttpMessageHandler
{
    private readonly Func<HttpRequestMessage, HttpResponseMessage> _respond;

    /// <summary>
    /// Creates a handler that answers every request through <paramref name="respond"/>.
    /// </summary>
    /// <param name="respond">
    /// Maps a request to the response it should receive. Throwing from here simulates a transport
    /// failure.
    /// </param>
    public StubHttpMessageHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) =>
        _respond = respond;

    /// <summary>
    /// Every request this handler was asked to send, in order.
    /// </summary>
    /// <remarks>
    /// Recorded because the request is half of what these tests assert on — a client that returns
    /// the right object having called the wrong URL is still broken.
    /// </remarks>
    public List<HttpRequestMessage> Requests { get; } = [];

    /// <summary>
    /// Records the request and returns whatever the delegate produces for it.
    /// </summary>
    /// <param name="request">The outgoing request.</param>
    /// <param name="cancellationToken">Observed so tests can exercise caller cancellation.</param>
    /// <returns>The scripted response.</returns>
    protected override Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        Requests.Add(request);

        return Task.FromResult(_respond(request));
    }
}
