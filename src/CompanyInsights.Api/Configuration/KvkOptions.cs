using System.ComponentModel.DataAnnotations;

namespace CompanyInsights.Api.Configuration;

/// <summary>
/// Settings for the outbound connection to the Dutch company register.
/// </summary>
/// <remarks>
/// Validated at startup rather than on first use, so a deployment with a missing or malformed base
/// address fails immediately instead of serving errors on the first lookup.
/// </remarks>
public sealed class KvkOptions
{
    /// <summary>
    /// The configuration section these settings bind from.
    /// </summary>
    public const string SectionName = "Integrations:Kvk";

    /// <summary>
    /// The register's base address, which is assigned to <c>HttpClient.BaseAddress</c>.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Typed as <see cref="Uri"/> so the parse happens once, at bind time, rather than at every
    /// call site. Being a <see cref="Uri"/> is not enough on its own to guarantee usability:
    /// <see cref="Uri"/> models relative references too, and <c>HttpClient.BaseAddress</c> rejects
    /// those. The absolute check therefore lives in the options registration.
    /// </para>
    /// <para>
    /// Declared non-nullable and initialised to <see langword="null"/> because validation
    /// guarantees a value before anything resolves these options; consumers would otherwise carry
    /// a null check the configuration has already ruled out.
    /// </para>
    /// </remarks>
    [Required]
    public Uri BaseUrl { get; set; } = null!;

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
