using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CompanyInsights.Api.Integrations.Kvk;
using CompanyInsights.Api.Tests.TestSupport;
using Shouldly;

namespace CompanyInsights.Api.Tests.Endpoints;

/// <summary>
/// Drives both endpoints end to end through the real host against the registered fakes, covering
/// every status the API can answer with.
/// </summary>
/// <remarks>
/// Nothing is substituted here. The point of these tests is the wiring the layers below cannot see:
/// that the validation filter runs before the handler, that a null service result becomes a 404,
/// and that each upstream exception reaches the global handler and comes back as the right status.
/// </remarks>
public sealed class CompanyEndpointsTests : IClassFixture<ApiFactory>
{
    private const string CompanyRoute = "/companies";

    private readonly ApiFactory _factory;

    public CompanyEndpointsTests(ApiFactory factory) => _factory = factory;

    public static TheoryData<string> BothEndpoints() => new()
    {
        $"{CompanyRoute}/{{0}}",
        $"{CompanyRoute}/{{0}}/competitor-prices",
    };

    [Fact]
    public async Task ReturnsTheCompanyWithTheExpectedBodyShape()
    {
        using var client = _factory.CreateClient();

        using var response = await client.GetAsync(
            $"{CompanyRoute}/{FakeKvkClient.PopulatedCompanyKvkNumber}",
            TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);

        var body = await response.Content.ReadFromJsonAsync<JsonElement>(
            TestContext.Current.CancellationToken);

        // Asserted on the raw JSON rather than a deserialised DTO, because the property names are
        // the contract. Deserialising into CompanyDto would pass even if every name were wrong.
        body.GetProperty("kvkNumber").GetString()
            .ShouldBe(FakeKvkClient.PopulatedCompanyKvkNumber);
        body.GetProperty("companyName").GetString().ShouldBe("Zonnestroom Vermeer B.V.");
        body.GetProperty("postalCode").GetString().ShouldBe("3512 JK");
        body.GetProperty("city").GetString().ShouldBe("Utrecht");
        body.GetProperty("industry").GetString()
            .ShouldBe("Generation of electricity from solar cells");
    }

    [Fact]
    public async Task ReturnsTheCompetitorPricesWithTheExpectedBodyShape()
    {
        using var client = _factory.CreateClient();

        using var response = await client.GetAsync(
            $"{CompanyRoute}/{FakeKvkClient.PopulatedCompanyKvkNumber}/competitor-prices",
            TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);

        var body = await response.Content.ReadFromJsonAsync<JsonElement>(
            TestContext.Current.CancellationToken);

        body.GetProperty("kvkNumber").GetString()
            .ShouldBe(FakeKvkClient.PopulatedCompanyKvkNumber);

        var prices = body.GetProperty("prices").EnumerateArray().ToList();

        // Two, not three: the fake's record carries a third item the mapping drops for having no
        // recognisable unit, and that drop should be visible from out here.
        prices.Count.ShouldBe(2);
        prices[0].GetProperty("product").GetString().ShouldBe("Electricity");
        prices[0].GetProperty("price").GetDecimal().ShouldBe(0.2847m);
        prices[0].GetProperty("unit").GetString().ShouldBe("kWh");
        prices[0].GetProperty("currency").GetString().ShouldBe("EUR");
        prices[1].GetProperty("unit").GetString().ShouldBe("m³");
    }

    [Theory]
    [MemberData(nameof(BothEndpoints))]
    public async Task ReturnsNotFoundWhenNeitherIntegrationHoldsARecord(string routeTemplate)
    {
        using var client = _factory.CreateClient();

        using var response = await client.GetAsync(
            string.Format(routeTemplate, FakeKvkClient.NotFoundKvkNumber),
            TestContext.Current.CancellationToken);

        // The handlers return a bodyless Results.NotFound; UseStatusCodePages gives it the same
        // ProblemDetails shape as every other failure, so a caller parses one format throughout.
        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        await ShouldBeAProblemDocument(response, 404);
    }

    [Theory]
    [MemberData(nameof(BothEndpoints))]
    public async Task ReturnsBadGatewayWhenTheIntegrationFails(string routeTemplate)
    {
        using var client = _factory.CreateClient();

        using var response = await client.GetAsync(
            string.Format(routeTemplate, FakeKvkClient.UpstreamErrorKvkNumber),
            TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.BadGateway);
        await ShouldExplainAnUpstreamFailure(response, 502);
    }

    [Theory]
    [MemberData(nameof(BothEndpoints))]
    public async Task ReturnsGatewayTimeoutWhenTheIntegrationTimesOut(string routeTemplate)
    {
        using var client = _factory.CreateClient();

        using var response = await client.GetAsync(
            string.Format(routeTemplate, FakeKvkClient.TimeoutKvkNumber),
            TestContext.Current.CancellationToken);

        // Specifically 504 and not 502: UpstreamTimeoutException derives from UpstreamException, so
        // a handler testing the base type first would answer 502 here and this is what catches it.
        response.StatusCode.ShouldBe(HttpStatusCode.GatewayTimeout);
        await ShouldExplainAnUpstreamFailure(response, 504);
    }

    [Theory]
    [InlineData("1234567")]
    [InlineData("123456789")]
    [InlineData("abcdefgh")]
    [InlineData("6814229a")]
    [InlineData("6814-297")]
    public async Task RejectsAMalformedKvkNumberOnBothEndpoints(string kvkNumber)
    {
        using var client = _factory.CreateClient();

        using var companyResponse = await client.GetAsync(
            $"{CompanyRoute}/{kvkNumber}",
            TestContext.Current.CancellationToken);
        using var pricesResponse = await client.GetAsync(
            $"{CompanyRoute}/{kvkNumber}/competitor-prices",
            TestContext.Current.CancellationToken);

        companyResponse.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        pricesResponse.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task DescribesWhyAKvkNumberWasRejected()
    {
        using var client = _factory.CreateClient();

        using var response = await client.GetAsync(
            $"{CompanyRoute}/1234567",
            TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        var body = await response.Content.ReadFromJsonAsync<JsonElement>(
            TestContext.Current.CancellationToken);

        // A ValidationProblemDetails body, so the caller learns which field was wrong rather than
        // only that something was.
        var errors = body.GetProperty("errors");
        var messages = errors.GetProperty("KvkNumber").EnumerateArray()
            .Select(message => message.GetString())
            .ToList();

        messages.ShouldContain("A KVK number is exactly 8 digits.");
    }

    [Fact]
    public async Task RejectsAMalformedNumberWithoutCallingTheIntegration()
    {
        using var client = _factory.CreateClient();

        // 00000500 makes the fake throw. Prefixing it into an invalid number proves the validator
        // short-circuits ahead of the client: were the call to go out, this would be a 502.
        using var response = await client.GetAsync(
            $"{CompanyRoute}/000005000",
            TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    private static async Task<JsonElement> ShouldBeAProblemDocument(
        HttpResponseMessage response,
        int status)
    {
        response.Content.Headers.ContentType?.MediaType.ShouldBe("application/problem+json");

        var body = await response.Content.ReadFromJsonAsync<JsonElement>(
            TestContext.Current.CancellationToken);

        body.GetProperty("status").GetInt32().ShouldBe(status);

        return body;
    }

    /// <summary>
    /// Asserts the extra promise the upstream failures make over a plain problem document: they
    /// explain themselves, and the explanation gives nothing away.
    /// </summary>
    /// <remarks>
    /// Kept separate from <see cref="ShouldBeAProblemDocument"/> because a 404 carries no detail at
    /// all — that body is written by the status-code middleware from the bare status, whereas these
    /// are written by the exception handler, which composes the text.
    /// </remarks>
    private static async Task ShouldExplainAnUpstreamFailure(
        HttpResponseMessage response,
        int status)
    {
        var body = await ShouldBeAProblemDocument(response, status);

        // The body names no dependency and repeats no upstream message: which integration broke is
        // an operational detail that belongs in the logs, not in a public error response.
        var detail = body.GetProperty("detail").GetString();
        detail.ShouldNotBeNullOrWhiteSpace();
        detail.ShouldNotContain("Kvk");
        detail.ShouldNotContain("CompetitorPricing");
    }
}
