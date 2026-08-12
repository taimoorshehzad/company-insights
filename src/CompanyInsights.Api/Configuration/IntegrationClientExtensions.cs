using CompanyInsights.Api.Integrations.CompetitorPricing;
using CompanyInsights.Api.Integrations.Kvk;
using Microsoft.Extensions.Http.Resilience;
using Microsoft.Extensions.Options;

namespace CompanyInsights.Api.Configuration;

/// <summary>
/// Registers the clients that talk to the outbound integrations.
/// </summary>
public static class IntegrationClientExtensions
{
    /// <summary>
    /// The flag that swaps every integration client for its in-memory stand-in.
    /// </summary>
    public const string UseFakesKey = "Integrations:UseFakes";

    /// <summary>
    /// Registers each integration client, choosing between the real and fake implementations.
    /// </summary>
    /// <param name="services">The service collection to register the clients on.</param>
    /// <param name="configuration">The configuration holding the fake switch.</param>
    /// <returns>The same <paramref name="services"/>, so registration calls can be chained.</returns>
    /// <remarks>
    /// <para>
    /// The seam exists because neither integration can be reached from a developer machine or a
    /// build agent: both are credentialed third-party services. Without a stand-in, running the API
    /// locally would mean every request failing at the first outbound call, and the only way to see
    /// the service work end to end would be to point it at production.
    /// </para>
    /// <para>
    /// It is a registration-time switch rather than a branch inside each client so that the real
    /// clients contain no test-only code paths. Whichever side is chosen, the rest of the
    /// application is written against <see cref="IKvkClient"/> and cannot tell the difference.
    /// </para>
    /// </remarks>
    public static IServiceCollection AddIntegrationClients(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        if (configuration.GetValue<bool>(UseFakesKey))
        {
            // Singleton because the fakes hold immutable data and no connection.
            services.AddSingleton<IKvkClient, FakeKvkClient>();
            services.AddSingleton<ICompetitorPricingClient, FakeCompetitorPricingClient>();
            return services;
        }

        services.AddHttpClient<IKvkClient, KvkHttpClient>((serviceProvider, httpClient) =>
                ApplyBaseAddress(httpClient, Settings<KvkOptions>(serviceProvider).BaseUrl))
            .AddStandardResilienceHandler()
            .Configure((resilience, serviceProvider) =>
                ApplyTimeouts(resilience, Settings<KvkOptions>(serviceProvider).TimeoutSeconds));

        services.AddHttpClient<ICompetitorPricingClient, CompetitorPricingHttpClient>(
                (serviceProvider, httpClient) => ApplyBaseAddress(
                    httpClient,
                    Settings<CompetitorPricingOptions>(serviceProvider).BaseUrl))
            .AddStandardResilienceHandler()
            .Configure((resilience, serviceProvider) => ApplyTimeouts(
                resilience,
                Settings<CompetitorPricingOptions>(serviceProvider).TimeoutSeconds));

        return services;
    }

    private static TOptions Settings<TOptions>(IServiceProvider serviceProvider)
        where TOptions : class =>
        serviceProvider.GetRequiredService<IOptions<TOptions>>().Value;

    /// <summary>
    /// Points a typed client at its integration and hands every deadline to the resilience pipeline.
    /// </summary>
    /// <param name="httpClient">The typed client being configured.</param>
    /// <param name="baseUrl">The integration's validated absolute base address.</param>
    private static void ApplyBaseAddress(HttpClient httpClient, Uri baseUrl)
    {
        httpClient.BaseAddress = baseUrl;

        // The resilience pipeline owns every deadline. HttpClient.Timeout spans the whole pipeline
        // including retries, so leaving it at its default would cut a retry sequence short and
        // surface as the wrong kind of failure.
        httpClient.Timeout = Timeout.InfiniteTimeSpan;
    }

    /// <summary>
    /// Derives the pipeline's three interdependent deadlines from a single configured timeout.
    /// </summary>
    /// <param name="resilience">The standard resilience options for one client.</param>
    /// <param name="timeoutSeconds">The integration's configured per-attempt timeout.</param>
    /// <remarks>
    /// Shared by both integrations because the relationship between the three values is a property
    /// of the standard handler rather than of either provider; letting the two copies drift would
    /// mean one of them silently violating a constraint the other respects.
    /// </remarks>
    private static void ApplyTimeouts(HttpStandardResilienceOptions resilience, int timeoutSeconds)
    {
        var attemptTimeout = TimeSpan.FromSeconds(timeoutSeconds);

        // TimeoutSeconds bounds a single attempt, which is what the setting describes. The total
        // budget is a multiple of it so that the retries the standard handler performs have room to
        // happen rather than being cut off by their own deadline.
        resilience.AttemptTimeout.Timeout = attemptTimeout;
        resilience.TotalRequestTimeout.Timeout = attemptTimeout * 3;

        // The handler requires a sampling window of at least twice the attempt timeout, and the
        // default is a fixed 30 seconds, which stops being true once the attempt timeout is
        // configurable. Deriving it keeps the pipeline valid across the whole allowed range.
        resilience.CircuitBreaker.SamplingDuration = attemptTimeout * 2;
    }
}
