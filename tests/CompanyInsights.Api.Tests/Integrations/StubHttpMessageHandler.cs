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
    private readonly TimeSpan _delay;

    /// <summary>
    /// Creates a handler that answers every request through <paramref name="respond"/>.
    /// </summary>
    /// <param name="respond">
    /// Maps a request to the response it should receive. Throwing from here simulates a transport
    /// failure.
    /// </param>
    /// <param name="delay">
    /// How long to stall before responding, or null to respond immediately. The stall observes the
    /// token handed to <see cref="SendAsync"/>, which is what makes it useful: that token is the
    /// linked one carrying both the caller's cancellation and the client's own deadline, so a
    /// stalled request ends however the real one would have.
    /// </param>
    public StubHttpMessageHandler(
        Func<HttpRequestMessage, HttpResponseMessage> respond,
        TimeSpan? delay = null)
    {
        _respond = respond;
        _delay = delay ?? TimeSpan.Zero;
    }

    /// <summary>
    /// Every request this handler was asked to send, in order.
    /// </summary>
    /// <remarks>
    /// Recorded because the request is half of what these tests assert on — a client that returns
    /// the right object having called the wrong URL is still broken.
    /// </remarks>
    public List<HttpRequestMessage> Requests { get; } = [];

    /// <summary>
    /// Records the request, stalls for the configured delay, and returns whatever the delegate
    /// produces for it.
    /// </summary>
    /// <param name="request">The outgoing request.</param>
    /// <param name="cancellationToken">
    /// Observed throughout the stall, so a request in flight ends the moment either the caller or
    /// the client's deadline says it should.
    /// </param>
    /// <returns>The scripted response.</returns>
    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        // Recorded before the stall so that a test which cancels mid-flight can still assert the
        // request was actually issued.
        Requests.Add(request);

        if (_delay > TimeSpan.Zero)
        {
            await Task.Delay(_delay, cancellationToken);
        }

        return _respond(request);
    }
}
