namespace CompanyInsights.Api.Configuration;

/// <summary>
/// Registers the configuration objects for the outbound integrations.
/// </summary>
public static class IntegrationOptionsExtensions
{
    /// <summary>
    /// Binds and validates <see cref="KvkOptions"/> and <see cref="CompetitorPricingOptions"/>.
    /// </summary>
    /// <param name="services">The service collection to register the options on.</param>
    /// <param name="configuration">The configuration to bind the integration sections from.</param>
    /// <returns>The same <paramref name="services"/>, so registration calls can be chained.</returns>
    /// <remarks>
    /// Both are validated with <c>ValidateOnStart</c>, which turns a misconfigured deployment into
    /// a failure to start rather than a request-time error. That is the intended trade: a process
    /// that refuses to boot is visible to whatever supervises it, whereas an integration that is
    /// only broken once traffic arrives looks healthy until a user finds it.
    /// </remarks>
    public static IServiceCollection AddIntegrationOptions(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddOptions<KvkOptions>()
            .Bind(configuration.GetSection(KvkOptions.SectionName))
            .ValidateDataAnnotations()
            .Validate(
                options => options.BaseUrl is { IsAbsoluteUri: true },
                AbsoluteUriRequired(KvkOptions.SectionName))
            .ValidateOnStart();

        services.AddOptions<CompetitorPricingOptions>()
            .Bind(configuration.GetSection(CompetitorPricingOptions.SectionName))
            .ValidateDataAnnotations()
            .Validate(
                options => options.BaseUrl is { IsAbsoluteUri: true },
                AbsoluteUriRequired(CompetitorPricingOptions.SectionName))
            .ValidateOnStart();

        return services;
    }

    /// <summary>
    /// Builds the failure message for a base address that bound but is not absolute.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The message names the full configuration path because the two integrations are configured
    /// identically; without it, an operator reading the startup failure cannot tell which is wrong.
    /// </para>
    /// <para>
    /// The pattern match this accompanies must also handle null, which reaches the delegate when the
    /// key is absent or blank — the configuration binder converts empty strings to null rather than
    /// failing. A value that cannot be parsed as a URI at all never reaches it: the binder throws
    /// while constructing the options, and <c>ValidateOnStart</c> forces that construction, so the
    /// process still refuses to start.
    /// </para>
    /// </remarks>
    /// <param name="sectionName">The configuration section the base address belongs to.</param>
    /// <returns>A message naming the offending setting and the shape expected of it.</returns>
    private static string AbsoluteUriRequired(string sectionName) =>
        $"{sectionName}:BaseUrl must be an absolute URI, for example 'https://host.example/v1/'.";
}
