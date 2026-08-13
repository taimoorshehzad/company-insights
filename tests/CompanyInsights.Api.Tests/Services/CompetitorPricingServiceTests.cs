using CompanyInsights.Api.ErrorHandling;
using CompanyInsights.Api.Integrations.CompetitorPricing;
using CompanyInsights.Api.Models;
using CompanyInsights.Api.Services;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Shouldly;

namespace CompanyInsights.Api.Tests.Services;

/// <summary>
/// Covers the pass-through rules for competitor pricing.
/// </summary>
/// <remarks>
/// There is no mapping to assert here, and that absence is the design: the unit and currency
/// mapping lives below the client interface so the HTTP client and the fake share one code path.
/// <c>CompetitorPriceMapperTests</c> covers it. What these tests pin down is that the service adds
/// nothing and hides nothing — an empty list stays distinct from null, and an upstream failure is
/// not swallowed on the way past.
/// </remarks>
public sealed class CompetitorPricingServiceTests
{
    private const string KvkNumber = "68142297";

    private readonly ICompetitorPricingClient _pricingClient =
        Substitute.For<ICompetitorPricingClient>();

    [Fact]
    public async Task ReturnsNullWhenTheProviderHoldsNoRecord()
    {
        _pricingClient.GetPricingAsync(KvkNumber, Arg.Any<CancellationToken>())
            .Returns((CompetitorPricesDto?)null);

        var prices = await CreateService()
            .GetPricingAsync(KvkNumber, TestContext.Current.CancellationToken);

        prices.ShouldBeNull();
    }

    [Fact]
    public async Task HandsBackWhateverTheClientMapped()
    {
        var expected = new CompetitorPricesDto
        {
            KvkNumber = KvkNumber,
            Prices =
            [
                new CompetitorPriceDto
                {
                    Product = "Electricity",
                    Price = 0.2847m,
                    Unit = "kWh",
                    Currency = "EUR",
                },
            ],
        };
        _pricingClient.GetPricingAsync(KvkNumber, Arg.Any<CancellationToken>()).Returns(expected);

        var prices = await CreateService()
            .GetPricingAsync(KvkNumber, TestContext.Current.CancellationToken);

        prices.ShouldBeSameAs(expected);
    }

    [Fact]
    public async Task KeepsAnEmptyPriceListDistinctFromNoRecord()
    {
        var empty = new CompetitorPricesDto { KvkNumber = KvkNumber, Prices = [] };
        _pricingClient.GetPricingAsync(KvkNumber, Arg.Any<CancellationToken>()).Returns(empty);

        var prices = await CreateService()
            .GetPricingAsync(KvkNumber, TestContext.Current.CancellationToken);

        // Collapsing this to null would turn "we know them and quote nothing" into "we have never
        // heard of them", and the endpoint would answer 404 to a company that exists.
        prices.ShouldNotBeNull();
        prices.Prices.ShouldBeEmpty();
    }

    [Fact]
    public async Task LetsAnUpstreamFailureThrough()
    {
        var thrown = new UpstreamException(
            "CompetitorPricing",
            "The pricing provider returned status 500.");
        _pricingClient.GetPricingAsync(KvkNumber, Arg.Any<CancellationToken>())
            .ThrowsAsync(thrown);

        var caught = await Should.ThrowAsync<UpstreamException>(
            () => CreateService().GetPricingAsync(KvkNumber, TestContext.Current.CancellationToken));

        caught.ShouldBeSameAs(thrown);
    }

    [Fact]
    public async Task LetsAnUpstreamTimeoutThroughAsATimeout()
    {
        var thrown = new UpstreamTimeoutException(
            "CompetitorPricing",
            "The pricing provider did not respond in time.");
        _pricingClient.GetPricingAsync(KvkNumber, Arg.Any<CancellationToken>())
            .ThrowsAsync(thrown);

        var caught = await Should.ThrowAsync<UpstreamTimeoutException>(
            () => CreateService().GetPricingAsync(KvkNumber, TestContext.Current.CancellationToken));

        caught.ShouldBeSameAs(thrown);
    }

    [Fact]
    public async Task PassesTheCallersCancellationTokenToTheClient()
    {
        using var cancellation = new CancellationTokenSource();
        _pricingClient.GetPricingAsync(KvkNumber, Arg.Any<CancellationToken>())
            .Returns((CompetitorPricesDto?)null);

        await CreateService().GetPricingAsync(KvkNumber, cancellation.Token);

        await _pricingClient.Received(1).GetPricingAsync(KvkNumber, cancellation.Token);
    }

    private CompetitorPricingService CreateService() => new(_pricingClient);
}
