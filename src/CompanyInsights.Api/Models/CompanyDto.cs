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
    /// The postal code of the company's registered address, in Dutch <c>1234 AB</c> form, or
    /// <see langword="null"/> when the register does not hold one.
    /// </summary>
    /// <remarks>
    /// Nullable because the register genuinely omits address fields for some registrations, and the
    /// honest way to say "not known" is to say nothing. An empty string would claim the register
    /// holds a blank postal code, which is a different and false statement.
    /// </remarks>
    public required string? PostalCode { get; init; }

    /// <summary>
    /// The city of the company's registered address, or <see langword="null"/> when the register
    /// does not hold one. Null means not known, as with <see cref="PostalCode"/>.
    /// </summary>
    public required string? City { get; init; }

    /// <summary>
    /// The company's line of business as classified by the register, or <see langword="null"/> when
    /// the register has not classified it. Free text rather than a code, because it is intended for
    /// display rather than for branching on.
    /// </summary>
    public required string? Industry { get; init; }
}
