using CompanyInsights.Api.Services;
using CompanyInsights.Api.Validation;
using FluentValidation;

namespace CompanyInsights.Api.Configuration;

/// <summary>
/// Registers the services the endpoints depend on, and the validators that guard them.
/// </summary>
public static class ApplicationServiceExtensions
{
    /// <summary>
    /// Adds the per-integration services and every validator in this assembly.
    /// </summary>
    /// <param name="services">The service collection to register on.</param>
    /// <returns>The same <paramref name="services"/>, so registration calls can be chained.</returns>
    /// <remarks>
    /// Scoped rather than singleton because the real clients are registered as typed
    /// <c>HttpClient</c>s, whose lifetime is shorter than the container's; a singleton service would
    /// capture one and go on using a handler the factory expected to rotate.
    /// </remarks>
    public static IServiceCollection AddApplicationServices(this IServiceCollection services)
    {
        services.AddScoped<ICompanyService, CompanyService>();
        services.AddScoped<ICompetitorPricingService, CompetitorPricingService>();

        // Scanned rather than listed one by one so that a new validator is picked up by existing
        // registration; a validator that exists but was never registered would silently let every
        // request through.
        services.AddValidatorsFromAssemblyContaining<CompanyLookupRequestValidator>();

        return services;
    }
}
