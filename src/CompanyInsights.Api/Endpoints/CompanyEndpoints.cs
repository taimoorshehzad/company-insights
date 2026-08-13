using CompanyInsights.Api.Models;
using CompanyInsights.Api.Services;
using CompanyInsights.Api.Validation;

namespace CompanyInsights.Api.Endpoints;

/// <summary>
/// Maps the company lookup and competitor pricing endpoints.
/// </summary>
/// <remarks>
/// The handlers do three things and no more: take the validated request, ask a service, and choose
/// between 200 and 404. Every other outcome is decided elsewhere — malformed input by the
/// validation filter, upstream failure by the global exception handler — so there is no branching
/// here to keep in step with those rules.
/// </remarks>
internal static class CompanyEndpoints
{
    /// <summary>
    /// Registers both endpoints under <c>/companies</c>.
    /// </summary>
    /// <param name="endpoints">The route builder to map onto.</param>
    /// <returns>The same <paramref name="endpoints"/>, so mapping calls can be chained.</returns>
    internal static IEndpointRouteBuilder MapCompanyEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var companies = endpoints.MapGroup("/companies").WithTags("Companies");

        companies.MapGet("/{kvkNumber}", GetCompanyAsync)
            .WithName("GetCompany")
            .WithSummary("Looks up a company by its KVK number.")
            .AddEndpointFilter<ValidationEndpointFilter<CompanyLookupRequest>>()
            .Produces<CompanyDto>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status502BadGateway)
            .ProducesProblem(StatusCodes.Status504GatewayTimeout);

        companies.MapGet("/{kvkNumber}/competitor-prices", GetCompetitorPricesAsync)
            .WithName("GetCompetitorPrices")
            .WithSummary("Lists competitor energy prices held for a company.")
            .AddEndpointFilter<ValidationEndpointFilter<CompanyLookupRequest>>()
            .Produces<CompetitorPricesDto>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status502BadGateway)
            .ProducesProblem(StatusCodes.Status504GatewayTimeout);

        return endpoints;
    }

    /// <summary>
    /// Returns one company, or 404 when the register holds none with that number.
    /// </summary>
    /// <param name="request">The validated route parameters.</param>
    /// <param name="companyService">Performs the lookup.</param>
    /// <param name="cancellationToken">Cancels the lookup when the caller disconnects.</param>
    /// <returns>200 with the company, or 404.</returns>
    private static async Task<IResult> GetCompanyAsync(
        [AsParameters] CompanyLookupRequest request,
        ICompanyService companyService,
        CancellationToken cancellationToken)
    {
        var company = await companyService.GetCompanyAsync(request.KvkNumber, cancellationToken);

        return company is null ? Results.NotFound() : Results.Ok(company);
    }

    /// <summary>
    /// Returns the prices held for one company, or 404 when the provider holds no record.
    /// </summary>
    /// <param name="request">The validated route parameters.</param>
    /// <param name="pricingService">Performs the lookup.</param>
    /// <param name="cancellationToken">Cancels the lookup when the caller disconnects.</param>
    /// <returns>
    /// 200 with the prices, or 404. A company with a record but nothing quotable answers 200 with
    /// an empty list, which is a different statement from 404 and is left to say so.
    /// </returns>
    private static async Task<IResult> GetCompetitorPricesAsync(
        [AsParameters] CompanyLookupRequest request,
        ICompetitorPricingService pricingService,
        CancellationToken cancellationToken)
    {
        var prices = await pricingService.GetPricingAsync(request.KvkNumber, cancellationToken);

        return prices is null ? Results.NotFound() : Results.Ok(prices);
    }
}
