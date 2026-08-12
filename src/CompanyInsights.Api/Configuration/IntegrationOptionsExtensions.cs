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
    /// identically; without it, an operator reading the startup failure cannot tell which of them
    /// is wrong.
    /// </para>
    /// <para>
    /// The pattern match this accompanies also covers null, which reaches the delegate when the
    /// key is absent and when it is blank — the configuration binder converts empty strings to
    /// null rather than failing. <c>[Required]</c> reports the same case in its own words, so both
    /// messages surface together and the operator sees that the setting is missing as well as what
    /// it should have looked like.
    /// </para>
    /// <para>
    /// A value that cannot be parsed as a URI at all never reaches this delegate: the binder
    /// throws while constructing the options, and because <c>ValidateOnStart</c> is what forces
    /// that construction, the process still refuses to start. The exception is the binder's rather
    /// than this one, and it already names the configuration path.
    /// </para>
    /// </remarks>
    /// <param name="sectionName">The configuration section the base address belongs to.</param>
    /// <returns>A message naming the offending setting and the shape expected of it.</returns>
    private static string AbsoluteUriRequired(string sectionName) =>
        $"{sectionName}:BaseUrl must be an absolute URI, for example 'https://host.example/v1/'.";
}
