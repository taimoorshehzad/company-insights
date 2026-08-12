using Microsoft.AspNetCore.Mvc.Testing;
using Shouldly;

namespace CompanyInsights.Api.Tests;

/// <summary>
/// Guards the composition root: if a service registration is missing or misconfigured the host
/// throws during <c>Build</c>, and these tests fail before any endpoint test gets a chance to.
/// </summary>
public sealed class ApplicationHostTests(WebApplicationFactory<Program> factory)
    : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory = factory;

    [Fact]
    public async Task ServesOpenApiDocument()
    {
        using var client = _factory.CreateClient();

        using var response = await client.GetAsync(
            "/openapi/v1.json",
            TestContext.Current.CancellationToken);

        response.IsSuccessStatusCode.ShouldBeTrue();
    }
}
