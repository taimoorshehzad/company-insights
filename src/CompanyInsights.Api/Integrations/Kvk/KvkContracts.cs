namespace CompanyInsights.Api.Integrations.Kvk;

/// <summary>
/// The company register's search result as it arrives on the wire.
/// </summary>
/// <remarks>
/// <para>
/// This type mirrors the upstream payload and is deliberately not reshaped: keeping the wire format
/// intact means a change upstream shows up in one place, and the translation into
/// <see cref="Models.CompanyDto"/> stays an explicit, reviewable step rather than something the
/// deserialiser does implicitly.
/// </para>
/// <para>
/// Every member is nullable because none of it is under this service's control. The register may
/// omit fields for companies with an incomplete registration, and a missing field should surface as
/// a mapping decision rather than a deserialisation failure.
/// </para>
/// </remarks>
internal sealed record KvkCompanyResponse
{
    /// <summary>The eight-digit Chamber of Commerce registration number.</summary>
    public string? KvkNumber { get; init; }

    /// <summary>The registered trade name. Named <c>name</c> upstream, not <c>companyName</c>.</summary>
    public string? Name { get; init; }

    /// <summary>The registered address, nested upstream rather than flattened onto the company.</summary>
    public KvkAddress? Address { get; init; }

    /// <summary>The line of business as classified by the register.</summary>
    public string? Industry { get; init; }
}

/// <summary>
/// The nested address object on <see cref="KvkCompanyResponse"/>, mirroring the wire format.
/// </summary>
/// <remarks>
/// Street and house number are carried even though the public contract does not expose them, so
/// that this type remains a faithful picture of the upstream response.
/// </remarks>
internal sealed record KvkAddress
{
    /// <summary>The street name.</summary>
    public string? Street { get; init; }

    /// <summary>
    /// The house number. A string rather than a number because Dutch house numbers carry letter
    /// and suffix additions such as <c>12A</c> or <c>3-bis</c>.
    /// </summary>
    public string? HouseNumber { get; init; }

    /// <summary>The postal code, in Dutch <c>1234 AB</c> form.</summary>
    public string? PostalCode { get; init; }

    /// <summary>The city.</summary>
    public string? City { get; init; }
}
