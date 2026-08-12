using System.ComponentModel.DataAnnotations;

namespace CompanyInsights.Api.Configuration;

/// <summary>
/// Validates that a string setting is an absolute <c>http</c> or <c>https</c> URI.
/// </summary>
/// <remarks>
/// Data annotations ship no equivalent: <see cref="UrlAttribute"/> matches a loose pattern rather
/// than parsing, and a relative value slips through it. Because a relative base address only fails
/// later, at the first outbound call, this attribute exists so the failure lands at startup with
/// the offending setting named.
/// </remarks>
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Field, AllowMultiple = false)]
public sealed class AbsoluteUriAttribute : ValidationAttribute
{
    /// <summary>
    /// Initialises the attribute with a message naming the setting and what was expected of it.
    /// </summary>
    public AbsoluteUriAttribute()
        : base("The {0} field must be an absolute http or https URI.")
    {
    }

    /// <summary>
    /// Reports whether the value is an absolute http or https URI.
    /// </summary>
    /// <param name="value">The setting value, expected to be a string.</param>
    /// <returns>
    /// <see langword="true"/> for a valid absolute URI, and also for null or blank values — those
    /// are <see cref="RequiredAttribute"/>'s concern, and reporting them here as well would emit
    /// two messages for one missing setting.
    /// </returns>
    public override bool IsValid(object? value)
    {
        if (value is not string candidate || string.IsNullOrWhiteSpace(candidate))
        {
            return true;
        }

        return Uri.TryCreate(candidate, UriKind.Absolute, out var uri)
            && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);
    }
}
