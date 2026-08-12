using CompanyInsights.Api.Configuration;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;
using Shouldly;

namespace CompanyInsights.Api.Tests.Configuration;

/// <summary>
/// Proves the integration options are validated at startup rather than on first use, so a
/// misconfigured deployment cannot reach the point of serving traffic.
/// </summary>
public sealed class IntegrationOptionsValidationTests
{
    public static TheoryData<string, Type, string?> MisconfiguredBaseUrls() => new()
    {
        // Absent entirely.
        { KvkOptions.SectionName, typeof(KvkOptions), null },
        { CompetitorPricingOptions.SectionName, typeof(CompetitorPricingOptions), null },

        // Present but blank.
        { KvkOptions.SectionName, typeof(KvkOptions), "" },

        // Present but relative, which HttpClient.BaseAddress would only reject on the first call.
        { KvkOptions.SectionName, typeof(KvkOptions), "/v1/companies" },
        { CompetitorPricingOptions.SectionName, typeof(CompetitorPricingOptions), "/v1/prices" },

        // A bare host with no scheme.
        { KvkOptions.SectionName, typeof(KvkOptions), "company-register.example" },
    };

    [Theory]
    [MemberData(nameof(MisconfiguredBaseUrls))]
    public void RefusesToStartWhenIntegrationBaseUrlIsMissingOrNotAbsolute(
        string sectionName,
        Type optionsType,
        string? baseUrl)
    {
        using var factory = new WebApplicationFactory<Program>();
        using var misconfigured = factory.WithWebHostBuilder(builder =>
            builder.ConfigureAppConfiguration(configuration => configuration.AddInMemoryCollection(
                new Dictionary<string, string?> { [$"{sectionName}:BaseUrl"] = baseUrl })));

        // CreateClient is what boots the host, so this is the startup path and not a manual
        // validation call.
        var exception = Should.Throw<OptionsValidationException>(() => misconfigured.CreateClient());

        exception.OptionsType.ShouldBe(optionsType);
    }
}
