using System.Net;
using System.Text;
using CompanyInsights.Api.ErrorHandling;
using CompanyInsights.Api.Integrations.Kvk;
using Microsoft.Extensions.Logging.Abstractions;
using Shouldly;

namespace CompanyInsights.Api.Tests.Integrations.Kvk;

/// <summary>
/// Covers how the client translates the register's wire responses into this service's vocabulary.
/// Every case is scripted at the message handler, because status codes and malformed bodies are
/// exactly what a mocked <c>IKvkClient</c> would hide.
/// </summary>
public sealed class KvkHttpClientTests
{
    private const string BaseAddress = "https://register.example/v1/";
    private const string KvkNumber = "68142297";

    private const string FullPayload = """
        {
          "kvkNumber": "68142297",
          "name": "Zonnestroom Vermeer B.V.",
          "industry": "Generation of electricity from solar cells",
          "address": {
            "street": "Ravelijnstraat",
            "houseNumber": "14",
            "postalCode": "3512 JK",
            "city": "Utrecht"
          }
        }
        """;

    [Fact]
    public async Task ReturnsEveryFieldOfASuccessfulPayload()
    {
        var (client, _) = CreateClient(_ => Json(HttpStatusCode.OK, FullPayload));

        var company = await client.GetCompanyAsync(KvkNumber, TestContext.Current.CancellationToken);

        company.ShouldNotBeNull();
        company.KvkNumber.ShouldBe("68142297");
        company.Name.ShouldBe("Zonnestroom Vermeer B.V.");
        company.Industry.ShouldBe("Generation of electricity from solar cells");
        company.Address.ShouldNotBeNull();
        company.Address.Street.ShouldBe("Ravelijnstraat");
        company.Address.HouseNumber.ShouldBe("14");
        company.Address.PostalCode.ShouldBe("3512 JK");
        company.Address.City.ShouldBe("Utrecht");
    }

    [Fact]
    public async Task RequestsTheCompanyByNumberUnderTheConfiguredBaseAddress()
    {
        var (client, handler) = CreateClient(_ => Json(HttpStatusCode.OK, FullPayload));

        await client.GetCompanyAsync(KvkNumber, TestContext.Current.CancellationToken);

        var request = handler.Requests.ShouldHaveSingleItem();
        request.Method.ShouldBe(HttpMethod.Get);
        request.RequestUri?.ToString().ShouldBe($"{BaseAddress}companies/{KvkNumber}");
    }

    [Fact]
    public async Task ReturnsNullWhenTheRegisterHasNoSuchCompany()
    {
        var (client, _) = CreateClient(_ => Json(HttpStatusCode.NotFound, """{ "detail": "unknown" }"""));

        var company = await client.GetCompanyAsync(KvkNumber, TestContext.Current.CancellationToken);

        // Not an exception: a number that was never issued is a fair question with a real answer.
        company.ShouldBeNull();
    }

    [Theory]
    [InlineData(HttpStatusCode.InternalServerError)]
    [InlineData(HttpStatusCode.BadGateway)]
    [InlineData(HttpStatusCode.ServiceUnavailable)]
    [InlineData(HttpStatusCode.Unauthorized)]
    [InlineData(HttpStatusCode.BadRequest)]
    public async Task ThrowsWhenTheRegisterReturnsAnErrorStatus(HttpStatusCode statusCode)
    {
        var (client, _) = CreateClient(_ => Json(statusCode, "{}"));

        var exception = await Should.ThrowAsync<UpstreamException>(
            () => client.GetCompanyAsync(KvkNumber, TestContext.Current.CancellationToken));

        // Exact type: an error status is not a timeout, and mapping it to one would tell the caller
        // to retry something that will fail again.
        exception.ShouldBeOfType<UpstreamException>();
        exception.Integration.ShouldBe("Kvk");
        exception.Message.ShouldContain(((int)statusCode).ToString());
    }

    [Fact]
    public async Task ThrowsWhenTheRegisterReturnsMalformedJson()
    {
        var (client, _) = CreateClient(_ => Json(HttpStatusCode.OK, """{ "kvkNumber": "681422"""));

        var exception = await Should.ThrowAsync<UpstreamException>(
            () => client.GetCompanyAsync(KvkNumber, TestContext.Current.CancellationToken));

        exception.ShouldBeOfType<UpstreamException>();
        exception.Integration.ShouldBe("Kvk");
    }

    [Theory]
    [InlineData("""{ "name": "Zonnestroom Vermeer B.V." }""")]
    [InlineData("""{ "kvkNumber": "68142297" }""")]
    [InlineData("""{ "kvkNumber": "68142297", "name": "   " }""")]
    [InlineData("null")]
    public async Task ThrowsWhenALoadBearingFieldIsAbsent(string payload)
    {
        var (client, _) = CreateClient(_ => Json(HttpStatusCode.OK, payload));

        // A record without a number or a name cannot be mapped or identified, so it is unusable
        // rather than merely incomplete.
        var exception = await Should.ThrowAsync<UpstreamException>(
            () => client.GetCompanyAsync(KvkNumber, TestContext.Current.CancellationToken));

        exception.ShouldBeOfType<UpstreamException>();
        exception.Integration.ShouldBe("Kvk");
    }

    [Fact]
    public async Task ReturnsTheCompanyWhenOnlyIndustryIsAbsent()
    {
        const string payload = """
            {
              "kvkNumber": "68142297",
              "name": "Zonnestroom Vermeer B.V.",
              "address": { "street": "Ravelijnstraat", "houseNumber": "14",
                           "postalCode": "3512 JK", "city": "Utrecht" }
            }
            """;
        var (client, _) = CreateClient(_ => Json(HttpStatusCode.OK, payload));

        var company = await client.GetCompanyAsync(KvkNumber, TestContext.Current.CancellationToken);

        company.ShouldNotBeNull();
        company.Industry.ShouldBeNull();
        company.Address?.City.ShouldBe("Utrecht");
    }

    [Fact]
    public async Task ReturnsTheCompanyWhenTheAddressIsAbsent()
    {
        const string payload = """
            { "kvkNumber": "68142297", "name": "Zonnestroom Vermeer B.V." }
            """;
        var (client, _) = CreateClient(_ => Json(HttpStatusCode.OK, payload));

        var company = await client.GetCompanyAsync(KvkNumber, TestContext.Current.CancellationToken);

        company.ShouldNotBeNull();
        company.Address.ShouldBeNull();
        company.Industry.ShouldBeNull();
    }

    private static (KvkHttpClient Client, StubHttpMessageHandler Handler) CreateClient(
        Func<HttpRequestMessage, HttpResponseMessage> respond)
    {
        var handler = new StubHttpMessageHandler(respond);
        var httpClient = new HttpClient(handler) { BaseAddress = new Uri(BaseAddress) };

        return (new KvkHttpClient(httpClient, NullLogger<KvkHttpClient>.Instance), handler);
    }

    private static HttpResponseMessage Json(HttpStatusCode statusCode, string body) =>
        new(statusCode) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
}
