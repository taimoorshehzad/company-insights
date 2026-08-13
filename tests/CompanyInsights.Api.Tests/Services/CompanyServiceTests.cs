using CompanyInsights.Api.ErrorHandling;
using CompanyInsights.Api.Integrations.Kvk;
using CompanyInsights.Api.Services;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Shouldly;

namespace CompanyInsights.Api.Tests.Services;

/// <summary>
/// Covers the translation from the register's record into the published contract, with the client
/// substituted so that only the mapping and the pass-through rules are under test.
/// </summary>
public sealed class CompanyServiceTests
{
    private const string KvkNumber = "68142297";

    private readonly IKvkClient _kvkClient = Substitute.For<IKvkClient>();

    [Fact]
    public async Task ReturnsNullWhenTheRegisterHasNoSuchCompany()
    {
        Returns(null);

        var company = await CreateService()
            .GetCompanyAsync(KvkNumber, TestContext.Current.CancellationToken);

        // Not-found travels the whole way as null. Turning it into an exception here would make a
        // legitimate question look like a fault.
        company.ShouldBeNull();
    }

    [Fact]
    public async Task FlattensAFullyPopulatedRecord()
    {
        Returns(new KvkCompanyResponse
        {
            KvkNumber = KvkNumber,
            Name = "Zonnestroom Vermeer B.V.",
            Industry = "Generation of electricity from solar cells",
            Address = new KvkAddress
            {
                Street = "Ravelijnstraat",
                HouseNumber = "14",
                PostalCode = "3512 JK",
                City = "Utrecht",
            },
        });

        var company = await CreateService()
            .GetCompanyAsync(KvkNumber, TestContext.Current.CancellationToken);

        company.ShouldNotBeNull();
        company.KvkNumber.ShouldBe(KvkNumber);
        company.CompanyName.ShouldBe("Zonnestroom Vermeer B.V.");
        company.PostalCode.ShouldBe("3512 JK");
        company.City.ShouldBe("Utrecht");
        company.Industry.ShouldBe("Generation of electricity from solar cells");
    }

    [Fact]
    public async Task ReportsAnAbsentAddressAsUnknownRatherThanBlank()
    {
        Returns(new KvkCompanyResponse
        {
            KvkNumber = KvkNumber,
            Name = "Zonnestroom Vermeer B.V.",
            Address = null,
            Industry = null,
        });

        var company = await CreateService()
            .GetCompanyAsync(KvkNumber, TestContext.Current.CancellationToken);

        // Null rather than empty string: the register holds nothing here, and an empty string would
        // assert that it holds a blank value.
        company.ShouldNotBeNull();
        company.PostalCode.ShouldBeNull();
        company.City.ShouldBeNull();
        company.Industry.ShouldBeNull();
        company.CompanyName.ShouldBe("Zonnestroom Vermeer B.V.");
    }

    [Fact]
    public async Task TreatsBlankUpstreamFieldsAsUnknown()
    {
        Returns(new KvkCompanyResponse
        {
            KvkNumber = KvkNumber,
            Name = "Zonnestroom Vermeer B.V.",
            Industry = "   ",
            Address = new KvkAddress { PostalCode = "", City = "  " },
        });

        var company = await CreateService()
            .GetCompanyAsync(KvkNumber, TestContext.Current.CancellationToken);

        company.ShouldNotBeNull();
        company.PostalCode.ShouldBeNull();
        company.City.ShouldBeNull();
        company.Industry.ShouldBeNull();
    }

    [Fact]
    public async Task EchoesTheRequestedNumberRatherThanThePayloadsOwn()
    {
        Returns(new KvkCompanyResponse
        {
            KvkNumber = "99999999",
            Name = "Zonnestroom Vermeer B.V.",
        });

        var company = await CreateService()
            .GetCompanyAsync(KvkNumber, TestContext.Current.CancellationToken);

        // The response answers the question that was asked, so the number in it is the number the
        // caller used.
        company.ShouldNotBeNull();
        company.KvkNumber.ShouldBe(KvkNumber);
    }

    [Fact]
    public async Task RejectsARecordWithNoName()
    {
        Returns(new KvkCompanyResponse { KvkNumber = KvkNumber, Name = null });

        // The client is contracted to reject this before the service sees it, so reaching here
        // means the client is broken. Better to say so than to publish a nameless company.
        var exception = await Should.ThrowAsync<UpstreamException>(
            () => CreateService().GetCompanyAsync(KvkNumber, TestContext.Current.CancellationToken));

        exception.Integration.ShouldBe("Kvk");
    }

    [Fact]
    public async Task LetsAnUpstreamFailureThrough()
    {
        var thrown = new UpstreamException("Kvk", "The company register returned status 500.");
        _kvkClient.GetCompanyAsync(KvkNumber, Arg.Any<CancellationToken>())
            .ThrowsAsync(thrown);

        var caught = await Should.ThrowAsync<UpstreamException>(
            () => CreateService().GetCompanyAsync(KvkNumber, TestContext.Current.CancellationToken));

        // The same instance, not a re-wrap: the service has nothing to add and swallowing it would
        // cost the endpoint its 502.
        caught.ShouldBeSameAs(thrown);
    }

    [Fact]
    public async Task LetsAnUpstreamTimeoutThroughAsATimeout()
    {
        var thrown = new UpstreamTimeoutException("Kvk", "The company register did not respond in time.");
        _kvkClient.GetCompanyAsync(KvkNumber, Arg.Any<CancellationToken>())
            .ThrowsAsync(thrown);

        var caught = await Should.ThrowAsync<UpstreamTimeoutException>(
            () => CreateService().GetCompanyAsync(KvkNumber, TestContext.Current.CancellationToken));

        // Specifically not downgraded to its base type, which would turn a 504 into a 502.
        caught.ShouldBeSameAs(thrown);
    }

    [Fact]
    public async Task PassesTheCallersCancellationTokenToTheClient()
    {
        using var cancellation = new CancellationTokenSource();
        Returns(new KvkCompanyResponse { KvkNumber = KvkNumber, Name = "Zonnestroom Vermeer B.V." });

        await CreateService().GetCompanyAsync(KvkNumber, cancellation.Token);

        await _kvkClient.Received(1).GetCompanyAsync(KvkNumber, cancellation.Token);
    }

    private CompanyService CreateService() => new(_kvkClient);

    private void Returns(KvkCompanyResponse? response) =>
        _kvkClient.GetCompanyAsync(KvkNumber, Arg.Any<CancellationToken>()).Returns(response);
}
