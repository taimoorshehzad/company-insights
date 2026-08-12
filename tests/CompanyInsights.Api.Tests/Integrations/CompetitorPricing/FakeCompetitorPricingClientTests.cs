using CompanyInsights.Api.Integrations.CompetitorPricing;
using CompanyInsights.Api.Integrations.Kvk;
using CompanyInsights.Api.Tests.TestSupport;
using Microsoft.Extensions.Logging;
using Shouldly;

namespace CompanyInsights.Api.Tests.Integrations.CompetitorPricing;

/// <summary>
/// Covers the fake's sample data, and in particular that it runs the real mapping over it.
/// </summary>
/// <remarks>
/// The fake exists so the API can be exercised without the provider, which only helps if what it
/// serves is produced the same way production data would be. A fake returning hand-written answers
/// would pass every test here except the one that watches an item get dropped.
/// </remarks>
public sealed class FakeCompetitorPricingClientTests
{
    [Fact]
    public async Task DropsTheUninterpretableItemFromItsOwnSampleRecord()
    {
        var logger = new RecordingLogger();
        var client = new FakeCompetitorPricingClient(new LoggerAdapter(logger));

        var prices = await client.GetPricingAsync(
            FakeKvkClient.PopulatedCompanyKvkNumber,
            TestContext.Current.CancellationToken);

        // Three items go in and two come out, because the district heating item carries neither
        // price field. The logged reason is the proof it went through the mapping rather than
        // simply never having been in the sample data.
        prices.ShouldNotBeNull();
        prices.Prices.Count.ShouldBe(2);
        prices.Prices[0].Unit.ShouldBe("kWh");
        prices.Prices[1].Unit.ShouldBe("m³");

        var message = logger.Messages.ShouldHaveSingleItem();
        message.ShouldContain("District heating");
        message.ShouldContain("no recognised");
    }

    [Fact]
    public async Task ReturnsNullForACompanyTheRegisterKnowsButTheProviderDoesNot()
    {
        var logger = new RecordingLogger();
        var client = new FakeCompetitorPricingClient(new LoggerAdapter(logger));

        var prices = await client.GetPricingAsync(
            FakeKvkClient.SecondCompanyKvkNumber,
            TestContext.Current.CancellationToken);

        prices.ShouldBeNull();
    }

    /// <summary>
    /// Presents a <see cref="RecordingLogger"/> as the generic logger the fake asks for.
    /// </summary>
    /// <param name="inner">The recorder every entry is forwarded to.</param>
    private sealed class LoggerAdapter(RecordingLogger inner) : ILogger<FakeCompetitorPricingClient>
    {
        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => inner.BeginScope(state);

        public bool IsEnabled(LogLevel logLevel) => inner.IsEnabled(logLevel);

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter) =>
            inner.Log(logLevel, eventId, state, exception, formatter);
    }
}
