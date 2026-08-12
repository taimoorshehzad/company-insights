using System.Net;
using System.Text;
using CompanyInsights.Api.ErrorHandling;
using CompanyInsights.Api.Integrations.CompetitorPricing;
using Microsoft.Extensions.Logging.Abstractions;
using Shouldly;

namespace CompanyInsights.Api.Tests.Integrations.CompetitorPricing;

/// <summary>
/// Covers how the client turns the provider's wire responses into published quotes, with the
/// unit-mapping and item-dropping rules as the centre of it. Scripted at the message handler, so
/// the payload shapes under test are the real ones rather than an interface's idea of them.
/// </summary>
public sealed class CompetitorPricingHttpClientTests
{
    private const string BaseAddress = "https://pricing.example/v1/";
    private const string KvkNumber = "68142297";

    /// <summary>A stall no passing test waits out; it bounds how long a broken one can hang.</summary>
    private static readonly TimeSpan Stall = TimeSpan.FromSeconds(2);

    /// <summary>The client's own deadline, an order of magnitude inside <see cref="Stall"/>.</summary>
    private static readonly TimeSpan ClientDeadline = TimeSpan.FromMilliseconds(50);

    /// <summary>How long the caller waits before giving up, well inside the client's deadline.</summary>
    private static readonly TimeSpan CallerPatience = TimeSpan.FromMilliseconds(20);

    [Fact]
    public async Task MapsAPricePerKilowattHourToElectricity()
    {
        const string payload = """
            {
              "companyId": "68142297",
              "prices": [
                { "product": "Electricity", "currency": "EUR", "pricePerKwh": 0.2847 }
              ]
            }
            """;
        var (client, _) = CreateClient(_ => Json(HttpStatusCode.OK, payload));

        var prices = await client.GetPricingAsync(KvkNumber, TestContext.Current.CancellationToken);

        prices.ShouldNotBeNull();
        prices.KvkNumber.ShouldBe(KvkNumber);
        var price = prices.Prices.ShouldHaveSingleItem();
        price.Product.ShouldBe("Electricity");
        price.Price.ShouldBe(0.2847m);
        price.Unit.ShouldBe("kWh");
        price.Currency.ShouldBe("EUR");
    }

    [Fact]
    public async Task MapsAPricePerCubicMetreToGas()
    {
        const string payload = """
            {
              "companyId": "68142297",
              "prices": [
                { "product": "Gas", "currency": "EUR", "pricePerM3": 1.3562 }
              ]
            }
            """;
        var (client, _) = CreateClient(_ => Json(HttpStatusCode.OK, payload));

        var prices = await client.GetPricingAsync(KvkNumber, TestContext.Current.CancellationToken);

        prices.ShouldNotBeNull();
        var price = prices.Prices.ShouldHaveSingleItem();
        price.Product.ShouldBe("Gas");
        price.Price.ShouldBe(1.3562m);
        price.Unit.ShouldBe("m³");
        price.Currency.ShouldBe("EUR");
    }

    [Fact]
    public async Task MapsElectricityAndGasInTheSameResponse()
    {
        var (client, _) = CreateClient(_ => Json(HttpStatusCode.OK, PayloadWithMiddleItem(null)));

        var prices = await client.GetPricingAsync(KvkNumber, TestContext.Current.CancellationToken);

        prices.ShouldNotBeNull();
        prices.Prices.Count.ShouldBe(2);
        ShouldBeTheElectricityQuote(prices.Prices[0]);
        ShouldBeTheGasQuote(prices.Prices[1]);
    }

    [Theory]
    // Neither decimal populated: nothing says what the number would have measured.
    [InlineData("""{ "product": "District heating", "currency": "EUR" }""")]
    // Both populated: the item contradicts itself about which product it is.
    [InlineData("""
        { "product": "District heating", "currency": "EUR", "pricePerKwh": 0.11, "pricePerM3": 0.22 }
        """)]
    // No currency: the amount cannot be denominated, so it cannot be shown or compared.
    [InlineData("""{ "product": "District heating", "pricePerKwh": 0.11 }""")]
    [InlineData("""{ "product": "District heating", "currency": "   ", "pricePerKwh": 0.11 }""")]
    // No product: a price that names nothing cannot be attributed to anything.
    [InlineData("""{ "currency": "EUR", "pricePerKwh": 0.11 }""")]
    // A null element, which JSON permits even though the contract's element type is not nullable.
    [InlineData("null")]
    public async Task DropsAnUninterpretableItemAndKeepsTheRest(string uninterpretableItem)
    {
        var (client, _) = CreateClient(
            _ => Json(HttpStatusCode.OK, PayloadWithMiddleItem(uninterpretableItem)));

        var prices = await client.GetPricingAsync(KvkNumber, TestContext.Current.CancellationToken);

        // The survivors are asserted in full, not merely counted. A count of two would still pass if
        // the mapping dropped the electricity quote and kept the uninterpretable one.
        prices.ShouldNotBeNull();
        prices.Prices.Count.ShouldBe(2);
        ShouldBeTheElectricityQuote(prices.Prices[0]);
        ShouldBeTheGasQuote(prices.Prices[1]);
    }

    [Fact]
    public async Task NeverEmitsAZeroPriceOrANullUnitForADroppedItem()
    {
        const string payload = """
            {
              "companyId": "68142297",
              "prices": [ { "product": "District heating", "currency": "EUR" } ]
            }
            """;
        var (client, _) = CreateClient(_ => Json(HttpStatusCode.OK, payload));

        var prices = await client.GetPricingAsync(KvkNumber, TestContext.Current.CancellationToken);

        // The failure this guards against is a defaulted item rather than a dropped one: zero is a
        // real price and would read as the cheapest offer on the market.
        prices.ShouldNotBeNull();
        prices.Prices.ShouldBeEmpty();
    }

    [Theory]
    [InlineData("""{ "companyId": "68142297", "prices": [] }""")]
    [InlineData("""{ "companyId": "68142297" }""")]
    [InlineData("""{ "companyId": "68142297", "prices": null }""")]
    public async Task ReturnsAnEmptyListWhenTheProviderQuotesNothing(string payload)
    {
        var (client, _) = CreateClient(_ => Json(HttpStatusCode.OK, payload));

        var prices = await client.GetPricingAsync(KvkNumber, TestContext.Current.CancellationToken);

        // Distinct from null: the provider holds a record for this company and is quoting nothing
        // in it, which is a different answer from having no record at all.
        prices.ShouldNotBeNull();
        prices.KvkNumber.ShouldBe(KvkNumber);
        prices.Prices.ShouldBeEmpty();
    }

    [Fact]
    public async Task ReturnsNullWhenTheProviderHoldsNoRecord()
    {
        var (client, _) = CreateClient(
            _ => Json(HttpStatusCode.NotFound, """{ "detail": "unknown" }"""));

        var prices = await client.GetPricingAsync(KvkNumber, TestContext.Current.CancellationToken);

        prices.ShouldBeNull();
    }

    [Theory]
    [InlineData("""{ "prices": [] }""")]
    [InlineData("""{ "companyId": "   ", "prices": [] }""")]
    [InlineData("null")]
    public async Task ThrowsWhenTheCompanyIdIsAbsent(string payload)
    {
        var (client, _) = CreateClient(_ => Json(HttpStatusCode.OK, payload));

        var exception = await Should.ThrowAsync<UpstreamException>(
            () => client.GetPricingAsync(KvkNumber, TestContext.Current.CancellationToken));

        exception.ShouldBeOfType<UpstreamException>();
        exception.Integration.ShouldBe("CompetitorPricing");
    }

    [Theory]
    [InlineData(HttpStatusCode.InternalServerError)]
    [InlineData(HttpStatusCode.BadGateway)]
    [InlineData(HttpStatusCode.ServiceUnavailable)]
    [InlineData(HttpStatusCode.Unauthorized)]
    public async Task ThrowsWhenTheProviderReturnsAnErrorStatus(HttpStatusCode statusCode)
    {
        var (client, _) = CreateClient(_ => Json(statusCode, "{}"));

        var exception = await Should.ThrowAsync<UpstreamException>(
            () => client.GetPricingAsync(KvkNumber, TestContext.Current.CancellationToken));

        exception.ShouldBeOfType<UpstreamException>();
        exception.Integration.ShouldBe("CompetitorPricing");
        exception.Message.ShouldContain(((int)statusCode).ToString());
    }

    [Fact]
    public async Task ThrowsWhenTheProviderReturnsMalformedJson()
    {
        var (client, _) = CreateClient(
            _ => Json(HttpStatusCode.OK, """{ "companyId": "68142"""));

        var exception = await Should.ThrowAsync<UpstreamException>(
            () => client.GetPricingAsync(KvkNumber, TestContext.Current.CancellationToken));

        exception.ShouldBeOfType<UpstreamException>();
        exception.Integration.ShouldBe("CompetitorPricing");
    }

    [Fact]
    public async Task RequestsPricingByQueryParameter()
    {
        var (client, handler) = CreateClient(
            _ => Json(HttpStatusCode.OK, PayloadWithMiddleItem(null)));

        await client.GetPricingAsync(KvkNumber, TestContext.Current.CancellationToken);

        var request = handler.Requests.ShouldHaveSingleItem();
        request.Method.ShouldBe(HttpMethod.Get);
        request.RequestUri?.ToString().ShouldBe($"{BaseAddress}pricing?kvk={KvkNumber}");
    }

    [Fact]
    public async Task EscapesTheNumberIntoTheQueryStringRatherThanConcatenatingIt()
    {
        var (client, handler) = CreateClient(
            _ => Json(HttpStatusCode.OK, PayloadWithMiddleItem(null)));

        // A value carrying query syntax would otherwise append a parameter of the caller's choosing
        // rather than merely producing a wrong lookup.
        await client.GetPricingAsync("681&admin=true", TestContext.Current.CancellationToken);

        var request = handler.Requests.ShouldHaveSingleItem();
        request.RequestUri?.Query.ShouldBe("?kvk=681%26admin%3Dtrue");
    }

    [Fact]
    public async Task ThrowsUpstreamTimeoutWhenTheClientsOwnDeadlineElapses()
    {
        var (client, _) = CreateClient(
            _ => Json(HttpStatusCode.OK, PayloadWithMiddleItem(null)),
            delay: Stall,
            clientDeadline: ClientDeadline);

        var exception = await Should.ThrowAsync<UpstreamTimeoutException>(
            () => client.GetPricingAsync(KvkNumber, TestContext.Current.CancellationToken));

        exception.Integration.ShouldBe("CompetitorPricing");
    }

    [Fact]
    public async Task PropagatesCancellationUnconvertedWhenTheCallerGivesUp()
    {
        var (client, handler) = CreateClient(
            _ => Json(HttpStatusCode.OK, PayloadWithMiddleItem(null)),
            delay: Stall);
        using var callerCancellation = new CancellationTokenSource();
        callerCancellation.CancelAfter(CallerPatience);

        // UpstreamTimeoutException does not derive from OperationCanceledException, so catching one
        // here is itself the proof that the caller's cancellation was left alone.
        await Should.ThrowAsync<OperationCanceledException>(
            () => client.GetPricingAsync(KvkNumber, callerCancellation.Token));

        handler.Requests.ShouldHaveSingleItem();
    }

    /// <summary>
    /// Builds a response holding a valid electricity quote, then <paramref name="middleItem"/>, then
    /// a valid gas quote — so a dropped middle item is visibly distinguishable from a mapping that
    /// dropped the wrong one.
    /// </summary>
    private static string PayloadWithMiddleItem(string? middleItem)
    {
        var middle = middleItem is null ? string.Empty : $"{middleItem},";

        return $$"""
            {
              "companyId": "68142297",
              "prices": [
                { "product": "Electricity", "currency": "EUR", "pricePerKwh": 0.2847 },
                {{middle}}
                { "product": "Gas", "currency": "EUR", "pricePerM3": 1.3562 }
              ]
            }
            """;
    }

    private static void ShouldBeTheElectricityQuote(Models.CompetitorPriceDto price)
    {
        price.Product.ShouldBe("Electricity");
        price.Price.ShouldBe(0.2847m);
        price.Unit.ShouldBe("kWh");
        price.Currency.ShouldBe("EUR");
    }

    private static void ShouldBeTheGasQuote(Models.CompetitorPriceDto price)
    {
        price.Product.ShouldBe("Gas");
        price.Price.ShouldBe(1.3562m);
        price.Unit.ShouldBe("m³");
        price.Currency.ShouldBe("EUR");
    }

    private static (CompetitorPricingHttpClient Client, StubHttpMessageHandler Handler) CreateClient(
        Func<HttpRequestMessage, HttpResponseMessage> respond,
        TimeSpan? delay = null,
        TimeSpan? clientDeadline = null)
    {
        var handler = new StubHttpMessageHandler(respond, delay);
        var httpClient = new HttpClient(handler) { BaseAddress = new Uri(BaseAddress) };

        if (clientDeadline is { } deadline)
        {
            httpClient.Timeout = deadline;
        }

        return (
            new CompetitorPricingHttpClient(
                httpClient,
                NullLogger<CompetitorPricingHttpClient>.Instance),
            handler);
    }

    private static HttpResponseMessage Json(HttpStatusCode statusCode, string body) =>
        new(statusCode) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
}
