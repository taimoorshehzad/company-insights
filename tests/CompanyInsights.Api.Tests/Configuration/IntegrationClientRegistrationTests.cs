using System.Globalization;
using System.Net;
using CompanyInsights.Api.Integrations.CompetitorPricing;
using CompanyInsights.Api.Integrations.Kvk;
using CompanyInsights.Api.Tests.Integrations;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace CompanyInsights.Api.Tests.Configuration;

/// <summary>
/// Covers the wiring in <see cref="CompanyInsights.Api.Configuration.IntegrationClientExtensions"/>
/// rather than the clients themselves: which implementation the container hands out, and whether
/// the resilience settings derived from <c>TimeoutSeconds</c> actually hold together.
/// </summary>
public sealed class IntegrationClientRegistrationTests
{
    [Theory]
    [InlineData(1)]
    [InlineData(10)]
    [InlineData(60)]
    public async Task BuildsAWorkingResiliencePipelineAcrossTheAllowedTimeoutRange(int timeoutSeconds)
    {
        using var factory = CreateFactory(useFakes: false, timeoutSeconds);
        using var httpClient = factory.CreateClient();
        var kvkClient = factory.Services.GetRequiredService<IKvkClient>();

        // The pipeline is built on the first request through it, not when the client is resolved,
        // so its options are validated here and nowhere earlier. The standard handler constrains
        // the attempt timeout, the total timeout and the circuit breaker's sampling window against
        // one another; all three are derived from TimeoutSeconds, so the whole configured range has
        // to be exercised to know the derivation is sound at its edges.
        var company = await kvkClient.GetCompanyAsync("68142297", TestContext.Current.CancellationToken);

        company.ShouldBeNull();

        // Both clients derive their deadlines from the same shared helper, but each has its own
        // pipeline built from its own options, so a constraint can hold for one and not the other.
        var pricingClient = factory.Services.GetRequiredService<ICompetitorPricingClient>();
        var prices = await pricingClient.GetPricingAsync("68142297", TestContext.Current.CancellationToken);

        prices.ShouldBeNull();
    }

    [Fact]
    public void ResolvesTheFakesWhenFakesAreEnabled()
    {
        using var factory = CreateFactory(useFakes: true, timeoutSeconds: 10);
        using var httpClient = factory.CreateClient();

        factory.Services.GetRequiredService<IKvkClient>().ShouldBeOfType<FakeKvkClient>();
        factory.Services.GetRequiredService<ICompetitorPricingClient>()
            .ShouldBeOfType<FakeCompetitorPricingClient>();
    }

    [Fact]
    public void ResolvesTheHttpClientsWhenFakesAreDisabled()
    {
        using var factory = CreateFactory(useFakes: false, timeoutSeconds: 10);
        using var httpClient = factory.CreateClient();

        factory.Services.GetRequiredService<IKvkClient>().ShouldBeOfType<KvkHttpClient>();
        factory.Services.GetRequiredService<ICompetitorPricingClient>()
            .ShouldBeOfType<CompetitorPricingHttpClient>();
    }

    private static WebApplicationFactory<Program> CreateFactory(bool useFakes, int timeoutSeconds)
    {
        var factory = new WebApplicationFactory<Program>();

        return factory.WithWebHostBuilder(builder =>
        {
            // UseSetting rather than ConfigureAppConfiguration: the fake switch is read once, while
            // services are being registered, which happens before the delegates added by
            // ConfigureAppConfiguration are applied. Host configuration is in place by then, so it
            // is the only layer from which this particular setting can be overridden at all.
            builder.UseSetting("Integrations:UseFakes", useFakes.ToString(CultureInfo.InvariantCulture));
            builder.UseSetting(
                "Integrations:Kvk:TimeoutSeconds",
                timeoutSeconds.ToString(CultureInfo.InvariantCulture));

            // Keeps the real handler chain, resilience pipeline and all, but stops it at the last
            // moment before the socket. Anything short of this would skip the pipeline entirely,
            // which is the one thing these tests exist to exercise.
            builder.ConfigureServices(services => services.ConfigureHttpClientDefaults(
                httpClientBuilder => httpClientBuilder.ConfigurePrimaryHttpMessageHandler(
                    () => new StubHttpMessageHandler(_ => new HttpResponseMessage(HttpStatusCode.NotFound)))));
        });
    }
}
