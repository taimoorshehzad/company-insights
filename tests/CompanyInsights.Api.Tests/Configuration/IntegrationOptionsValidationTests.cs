using CompanyInsights.Api.Configuration;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Shouldly;

namespace CompanyInsights.Api.Tests.Configuration;

/// <summary>
/// Proves the integration base addresses are validated at startup rather than on first use, so a
/// misconfigured deployment cannot reach the point of serving traffic.
/// </summary>
public sealed class IntegrationOptionsValidationTests
{
    public static TheoryData<string, string?> UnusableBaseUrls() => new()
    {
        // Absent entirely.
        { KvkOptions.SectionName, null },
        { CompetitorPricingOptions.SectionName, null },

        // Present but blank; the binder turns an empty string into null rather than failing.
        { KvkOptions.SectionName, "" },

        // Parses, but only as a relative reference, which HttpClient.BaseAddress rejects.
        { KvkOptions.SectionName, "/v1/companies" },
        { CompetitorPricingOptions.SectionName, "/v1/prices" },
        { KvkOptions.SectionName, "company-register.example" },
        { CompetitorPricingOptions.SectionName, @"ht!tp://\::" },

        // Does not parse as a Uri at all.
        { KvkOptions.SectionName, "http://" },
        { CompetitorPricingOptions.SectionName, "https://[oops" },
    };

    [Theory]
    [MemberData(nameof(UnusableBaseUrls))]
    public void RefusesToStartWhenIntegrationBaseUrlIsNotAnAbsoluteUri(string sectionName, string? baseUrl)
    {
        using var factory = new WebApplicationFactory<Program>();
        using var misconfigured = factory.WithWebHostBuilder(builder =>
            builder.ConfigureAppConfiguration(configuration => configuration.AddInMemoryCollection(
                new Dictionary<string, string?> { [$"{sectionName}:BaseUrl"] = baseUrl })));

        // CreateClient is what boots the host, so this exercises the startup path rather than
        // calling a validator directly.
        var exception = Should.Throw<Exception>(() => misconfigured.CreateClient());

        // Two different exception types reach here and the distinction is not worth asserting on.
        // A value that binds but is unusable fails the registered validators and surfaces as an
        // OptionsValidationException; a value that cannot be parsed as a Uri fails inside the
        // binder first and surfaces as an InvalidOperationException. What matters either way is
        // that the host refused to start and that the failure names the setting at fault, since an
        // operator reading it has two identically shaped sections to choose between.
        MessageChain(exception).ShouldContain(
            message => message.Contains($"{sectionName}:BaseUrl", StringComparison.Ordinal),
            customMessage: $"No message in the exception chain named '{sectionName}:BaseUrl'.");
    }

    private static IReadOnlyList<string> MessageChain(Exception exception)
    {
        var messages = new List<string>();

        for (Exception? current = exception; current is not null; current = current.InnerException)
        {
            messages.Add(current.Message);
        }

        return messages;
    }
}
