using System.ComponentModel.DataAnnotations;

namespace CompanyInsights.Api.Configuration;

/// <summary>
/// Settings for the outbound connection to the competitor pricing provider.
/// </summary>
/// <remarks>
/// Kept separate from <see cref="KvkOptions"/> rather than folded into one shared type: the two
/// integrations are independently addressable and will diverge as provider-specific settings such
/// as API keys or product filters are added.
/// </remarks>
public sealed class CompetitorPricingOptions
{
    /// <summary>
    /// The configuration section these settings bind from.
    /// </summary>
    public const string SectionName = "Integrations:CompetitorPricing";

    /// <summary>
    /// The provider's base address. Must be absolute, because it is assigned to
    /// <c>HttpClient.BaseAddress</c>, which silently produces unusable request URIs otherwise.
    /// </summary>
    [Required(AllowEmptyStrings = false)]
    [AbsoluteUri]
    public string BaseUrl { get; set; } = string.Empty;

    /// <summary>
    /// How long a single request to the provider may take before it is abandoned.
    /// </summary>
    /// <remarks>
    /// Seconds rather than a <see cref="TimeSpan"/> so the setting stays a plain number in
    /// configuration. The range is bounded at both ends: below a second no realistic call
    /// completes, and beyond a minute the caller has given up long before this service does.
    /// </remarks>
    [Range(1, 60)]
    public int TimeoutSeconds { get; set; } = 10;
}
