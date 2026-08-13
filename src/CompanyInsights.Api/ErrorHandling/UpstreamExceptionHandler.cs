using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace CompanyInsights.Api.ErrorHandling;

/// <summary>
/// Translates this project's upstream failures into status codes and ProblemDetails bodies.
/// </summary>
/// <remarks>
/// <para>
/// Matches only on types this project defines. The integration clients already convert whatever
/// their transport and resilience libraries throw into <see cref="UpstreamException"/> or
/// <see cref="UpstreamTimeoutException"/>, so error handling never has to name a library type. That
/// keeps the mapping stable across a change of HTTP or resilience stack, and keeps the question it
/// answers a domain one: was this a dependency failing, or a dependency being slow?
/// </para>
/// <para>
/// Anything unrecognised is left unhandled and becomes a 500 through the framework's own path.
/// </para>
/// </remarks>
internal sealed class UpstreamExceptionHandler : IExceptionHandler
{
    private readonly IProblemDetailsService _problemDetailsService;
    private readonly ILogger<UpstreamExceptionHandler> _logger;

    /// <summary>
    /// Initialises the handler.
    /// </summary>
    /// <param name="problemDetailsService">Writes the ProblemDetails body.</param>
    /// <param name="logger">Records the failure with the integration that caused it.</param>
    public UpstreamExceptionHandler(
        IProblemDetailsService problemDetailsService,
        ILogger<UpstreamExceptionHandler> logger)
    {
        _problemDetailsService = problemDetailsService;
        _logger = logger;
    }

    /// <summary>
    /// Maps an upstream failure to a response, or declines the exception.
    /// </summary>
    /// <param name="httpContext">The request that failed.</param>
    /// <param name="exception">The exception that ended it.</param>
    /// <param name="cancellationToken">Cancels writing the response.</param>
    /// <returns>
    /// <see langword="true"/> when a response was written, <see langword="false"/> to leave the
    /// exception to the framework.
    /// </returns>
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        if (exception is OperationCanceledException && httpContext.RequestAborted.IsCancellationRequested)
        {
            // The caller disconnected. Returning false leaves this unhandled, which means the
            // framework will log it as an unhandled exception — that noise is accepted on purpose.
            // There is no response to write: the connection is gone, so anything produced here goes
            // nowhere. It is also not a 504. Nothing upstream was slow or broken; the client simply
            // stopped waiting, and recording that as a gateway timeout would blame a dependency for
            // a decision the caller made.
            return false;
        }

        // Ordered from the more specific type outwards: UpstreamTimeoutException derives from
        // UpstreamException, so testing the base type first would answer 502 to every timeout.
        var statusCode = exception switch
        {
            UpstreamTimeoutException => StatusCodes.Status504GatewayTimeout,
            UpstreamException => StatusCodes.Status502BadGateway,
            _ => (int?)null,
        };

        if (statusCode is not { } status)
        {
            return false;
        }

        var integration = exception is UpstreamException upstream ? upstream.Integration : "unknown";

        _logger.LogError(
            exception,
            "Integration {Integration} failed; responding {StatusCode} to {Method} {Path}.",
            integration,
            status,
            httpContext.Request.Method,
            httpContext.Request.Path);

        httpContext.Response.StatusCode = status;

        return await _problemDetailsService.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            Exception = exception,
            ProblemDetails = new ProblemDetails
            {
                Status = status,
                Title = status == StatusCodes.Status504GatewayTimeout
                    ? "Upstream timeout"
                    : "Upstream failure",

                // Deliberately says nothing about which dependency failed or why. That belongs in
                // the log line above, where operators can see it; a caller learns only that the
                // fault was not theirs and whether retrying is worth attempting.
                Detail = status == StatusCodes.Status504GatewayTimeout
                    ? "An upstream service did not respond in time. Retrying may succeed."
                    : "An upstream service could not be reached or returned an unusable response.",
            },
        });
    }
}
