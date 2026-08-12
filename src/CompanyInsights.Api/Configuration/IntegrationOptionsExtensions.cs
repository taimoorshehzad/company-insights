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
            .ValidateOnStart();

        services.AddOptions<CompetitorPricingOptions>()
            .Bind(configuration.GetSection(CompetitorPricingOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        return services;
    }
}
