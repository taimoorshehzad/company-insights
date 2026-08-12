namespace CompanyInsights.Api.ErrorHandling;

/// <summary>
/// Thrown when an outbound integration was reached but could not supply a usable answer: it
/// returned an error status, the transport failed, or the payload it sent back cannot be trusted.
/// </summary>
/// <remarks>
/// <para>
/// This is deliberately not used for "the thing you asked about does not exist". A company that is
/// absent from the register is a normal outcome the caller asked a fair question to get, and the
/// clients express it as a null return instead.
/// </para>
/// <para>
/// Translated to <c>502 Bad Gateway</c> by the global exception handler. Note that
/// <see cref="UpstreamTimeoutException"/> derives from this type and maps to a different status,
/// so any handler must match the more specific type first.
/// </para>
/// </remarks>
public class UpstreamException : Exception
{
    /// <summary>
    /// Initialises the exception for a named integration.
    /// </summary>
    /// <param name="integration">The integration that failed, for example <c>Kvk</c>.</param>
    /// <param name="message">A description of the failure, safe to log.</param>
    public UpstreamException(string integration, string message)
        : base(message) => Integration = integration;

    /// <summary>
    /// Initialises the exception for a named integration, preserving the underlying failure.
    /// </summary>
    /// <param name="integration">The integration that failed, for example <c>Kvk</c>.</param>
    /// <param name="message">A description of the failure, safe to log.</param>
    /// <param name="innerException">The transport or deserialisation failure behind this one.</param>
    public UpstreamException(string integration, string message, Exception innerException)
        : base(message, innerException) => Integration = integration;

    /// <summary>
    /// Which integration failed.
    /// </summary>
    /// <remarks>
    /// Carried on the exception rather than left to the message so that logs and metrics can group
    /// by integration without parsing prose. It is not surfaced in the API response, which says
    /// only that an upstream dependency failed.
    /// </remarks>
    public string Integration { get; }
}
