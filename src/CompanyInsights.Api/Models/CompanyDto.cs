namespace CompanyInsights.Api.Models;

/// <summary>
/// A company as this API exposes it, flattened from the upstream company register's nested
/// representation so consumers get one object with no optional sub-resources to navigate.
/// </summary>
/// <remarks>
/// Property names serialise to camelCase: minimal APIs use <c>JsonSerializerDefaults.Web</c>, whose
/// naming policy is camelCase, so no per-property attributes are needed to produce that shape.
/// </remarks>
public sealed record CompanyDto
{
    /// <summary>
    /// The eight-digit Dutch Chamber of Commerce registration number the company was looked up by,
    /// echoed back so a response can be correlated with its request without tracking the URL.
    /// </summary>
    public required string KvkNumber { get; init; }

    /// <summary>
    /// The company's registered trade name.
    /// </summary>
    public required string CompanyName { get; init; }

    /// <summary>
    /// The postal code of the company's registered address, in Dutch <c>1234 AB</c> form.
    /// </summary>
    public required string PostalCode { get; init; }

    /// <summary>
    /// The city of the company's registered address.
    /// </summary>
    public required string City { get; init; }

    /// <summary>
    /// The company's line of business as classified by the register. Free text rather than a code,
    /// because it is intended for display rather than for branching on.
    /// </summary>
    public required string Industry { get; init; }
}
