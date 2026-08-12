using System.ComponentModel.DataAnnotations;

namespace CompanyInsights.Api.Configuration;

/// <summary>
/// Settings for the outbound connection to the Dutch company register.
/// </summary>
/// <remarks>
/// Validated with data annotations at startup rather than on first use, so a deployment with a
/// missing or malformed base address fails immediately instead of serving errors on the first
/// lookup.
/// </remarks>
public sealed class KvkOptions
{
    /// <summary>
    /// The configuration section these settings bind from.
    /// </summary>
    public const string SectionName = "Integrations:Kvk";

    /// <summary>
    /// The register's base address. Must be absolute, because it is assigned to
    /// <c>HttpClient.BaseAddress</c>, which silently produces unusable request URIs otherwise.
    /// </summary>
    [Required(AllowEmptyStrings = false)]
    [AbsoluteUri]
    public string BaseUrl { get; set; } = string.Empty;

    /// <summary>
    /// How long a single request to the register may take before it is abandoned.
    /// </summary>
    /// <remarks>
    /// Seconds rather than a <see cref="TimeSpan"/> so the setting stays a plain number in
    /// configuration. The range is bounded at both ends: below a second no realistic call
    /// completes, and beyond a minute the caller has given up long before this service does.
    /// </remarks>
    [Range(1, 60)]
    public int TimeoutSeconds { get; set; } = 10;
}
