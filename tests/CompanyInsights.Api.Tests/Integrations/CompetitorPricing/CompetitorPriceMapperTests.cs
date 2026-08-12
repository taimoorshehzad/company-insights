using CompanyInsights.Api.Integrations.CompetitorPricing;
using CompanyInsights.Api.Tests.TestSupport;
using Shouldly;

namespace CompanyInsights.Api.Tests.Integrations.CompetitorPricing;

/// <summary>
/// Covers the mapping rules directly, on plain objects rather than through a wire response.
/// </summary>
/// <remarks>
/// These are a different assertion from the HTTP client tests, which now prove only that the client
/// calls the mapper at all. Here each rule is exercised on its own, including the reason it logs —
/// a rule that drops the right item for the wrong stated reason is a rule an operator cannot debug.
/// </remarks>
public sealed class CompetitorPriceMapperTests
{
    private const string KvkNumber = "68142297";

    [Fact]
    public void MapsAPricePerKilowattHourToElectricity()
    {
        var logger = new RecordingLogger();
        var item = new CompetitorPricingItem
        {
            Product = "Electricity",
            Currency = "EUR",
            PricePerKwh = 0.2847m,
        };

        var price = CompetitorPriceMapper.MapPrice(item, KvkNumber, logger);

        price.ShouldNotBeNull();
        price.Product.ShouldBe("Electricity");
        price.Price.ShouldBe(0.2847m);
        price.Unit.ShouldBe("kWh");
        price.Currency.ShouldBe("EUR");
        logger.Messages.ShouldBeEmpty();
    }

    [Fact]
    public void MapsAPricePerCubicMetreToGas()
    {
        var logger = new RecordingLogger();
        var item = new CompetitorPricingItem
        {
            Product = "Gas",
            Currency = "EUR",
            PricePerM3 = 1.3562m,
        };

        var price = CompetitorPriceMapper.MapPrice(item, KvkNumber, logger);

        price.ShouldNotBeNull();
        price.Product.ShouldBe("Gas");
        price.Price.ShouldBe(1.3562m);
        price.Unit.ShouldBe("m³");
        price.Currency.ShouldBe("EUR");
        logger.Messages.ShouldBeEmpty();
    }

    [Fact]
    public void DropsANullItem()
    {
        var logger = new RecordingLogger();

        CompetitorPriceMapper.MapPrice(null, KvkNumber, logger).ShouldBeNull();

        logger.Messages.ShouldHaveSingleItem().ShouldContain("null price item");
    }

    [Fact]
    public void DropsAnItemWithNoProduct()
    {
        var logger = new RecordingLogger();
        var item = new CompetitorPricingItem { Currency = "EUR", PricePerKwh = 0.11m };

        CompetitorPriceMapper.MapPrice(item, KvkNumber, logger).ShouldBeNull();

        logger.Messages.ShouldHaveSingleItem().ShouldContain("no product");
    }

    [Fact]
    public void DropsAnItemWithNeitherPricePopulated()
    {
        var logger = new RecordingLogger();
        var item = new CompetitorPricingItem { Product = "District heating", Currency = "EUR" };

        CompetitorPriceMapper.MapPrice(item, KvkNumber, logger).ShouldBeNull();

        var message = logger.Messages.ShouldHaveSingleItem();
        message.ShouldContain("no recognised");
        message.ShouldContain("District heating");
    }

    [Fact]
    public void DropsAnItemWithBothPricesPopulated()
    {
        var logger = new RecordingLogger();
        var item = new CompetitorPricingItem
        {
            Product = "District heating",
            Currency = "EUR",
            PricePerKwh = 0.11m,
            PricePerM3 = 0.22m,
        };

        // Neither value is preferred over the other. The item disagrees with itself about which
        // product it describes, and choosing one would publish a number the provider never quoted
        // for that unit.
        CompetitorPriceMapper.MapPrice(item, KvkNumber, logger).ShouldBeNull();

        var message = logger.Messages.ShouldHaveSingleItem();
        message.ShouldContain("ambiguous");
        message.ShouldContain("District heating");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void DropsAnItemWithNoCurrency(string? currency)
    {
        var logger = new RecordingLogger();
        var item = new CompetitorPricingItem
        {
            Product = "District heating",
            Currency = currency,
            PricePerKwh = 0.11m,
        };

        CompetitorPriceMapper.MapPrice(item, KvkNumber, logger).ShouldBeNull();

        logger.Messages.ShouldHaveSingleItem().ShouldContain("no currency");
    }

    [Fact]
    public void LogsADistinguishableReasonForEverySkip()
    {
        var logger = new RecordingLogger();

        foreach (var item in OneItemPerSkipReason())
        {
            CompetitorPriceMapper.MapPrice(item, KvkNumber, logger).ShouldBeNull();
        }

        // Five rules, five wordings. Sharing a message between two rules would leave an operator
        // unable to tell from a log line which one rejected the item.
        logger.Messages.Count.ShouldBe(5);
        logger.Messages.Distinct().Count().ShouldBe(5);
    }

    [Fact]
    public void KeepsTheGoodItemsWhenMappingAListContainingBadOnes()
    {
        var logger = new RecordingLogger();
        List<CompetitorPricingItem> items =
        [
            new() { Product = "Electricity", Currency = "EUR", PricePerKwh = 0.2847m },
            new() { Product = "District heating", Currency = "EUR" },
            new() { Product = "Gas", Currency = "EUR", PricePerM3 = 1.3562m },
        ];

        var prices = CompetitorPriceMapper.MapPrices(items, KvkNumber, logger);

        // Asserted in full rather than counted: dropping the electricity quote instead of the
        // district heating one would also leave two entries.
        prices.Count.ShouldBe(2);
        prices[0].Product.ShouldBe("Electricity");
        prices[0].Unit.ShouldBe("kWh");
        prices[1].Product.ShouldBe("Gas");
        prices[1].Unit.ShouldBe("m³");
        logger.Messages.ShouldHaveSingleItem();
    }

    [Fact]
    public void ReturnsAnEmptyListWhenThereAreNoItemsAtAll()
    {
        var logger = new RecordingLogger();

        CompetitorPriceMapper.MapPrices(null, KvkNumber, logger).ShouldBeEmpty();

        logger.Messages.ShouldBeEmpty();
    }

    /// <summary>
    /// One representative item for each distinct reason the mapping drops something.
    /// </summary>
    private static IEnumerable<CompetitorPricingItem?> OneItemPerSkipReason()
    {
        yield return null;

        yield return new CompetitorPricingItem { Currency = "EUR", PricePerKwh = 0.11m };

        yield return new CompetitorPricingItem { Product = "District heating", Currency = "EUR" };

        yield return new CompetitorPricingItem
        {
            Product = "District heating",
            Currency = "EUR",
            PricePerKwh = 0.11m,
            PricePerM3 = 0.22m,
        };

        yield return new CompetitorPricingItem { Product = "District heating", PricePerKwh = 0.11m };
    }
}
