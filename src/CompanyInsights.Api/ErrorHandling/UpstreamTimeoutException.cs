namespace CompanyInsights.Api.ErrorHandling;

/// <summary>
/// Thrown when an outbound integration did not answer within the time allowed for it.
/// </summary>
/// <remarks>
/// <para>
/// Derives from <see cref="UpstreamException"/> because a timeout is a kind of upstream failure and
/// code that only cares that the dependency broke should not have to name both types. It is
/// separate because it maps to <c>504 Gateway Timeout</c> rather than <c>502</c>, which tells a
/// caller that retrying may succeed where an error status suggests it will not.
/// </para>
/// <para>
/// Raised only for a timeout the client imposed. A caller who abandons the request cancels their
/// own token, and that surfaces as <see cref="OperationCanceledException"/> instead — no response
/// is owed to a caller who has already gone away, and counting it as an upstream fault would blame
/// the dependency for the client's choice.
/// </para>
/// </remarks>
public sealed class UpstreamTimeoutException : UpstreamException
{
    /// <summary>
    /// Initialises the exception for a named integration.
    /// </summary>
    /// <param name="integration">The integration that timed out, for example <c>Kvk</c>.</param>
    /// <param name="message">A description of the timeout, safe to log.</param>
    public UpstreamTimeoutException(string integration, string message)
        : base(integration, message)
    {
    }

    /// <summary>
    /// Initialises the exception for a named integration, preserving the underlying failure.
    /// </summary>
    /// <param name="integration">The integration that timed out, for example <c>Kvk</c>.</param>
    /// <param name="message">A description of the timeout, safe to log.</param>
    /// <param name="innerException">The cancellation or timeout that triggered this one.</param>
    public UpstreamTimeoutException(string integration, string message, Exception innerException)
        : base(integration, message, innerException)
    {
    }
}
