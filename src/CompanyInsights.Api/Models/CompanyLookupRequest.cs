using Microsoft.AspNetCore.Mvc;

namespace CompanyInsights.Api.Models;

/// <summary>
/// The route parameters both company endpoints take.
/// </summary>
/// <remarks>
/// <para>
/// One record serves both endpoints because both are addressed the same way: by a single
/// registration number in the path. Splitting it per endpoint would duplicate the type and its
/// validator to describe an identical input, and would let the two drift into disagreeing about
/// what a valid KVK number is.
/// </para>
/// <para>
/// Bound with <c>[AsParameters]</c> rather than taken as a raw string parameter so the value
/// arrives as a validated object. A loose string would have to be checked inside the handler, after
/// the endpoint filter has already run and waved the request through.
/// </para>
/// </remarks>
/// <param name="KvkNumber">
/// The eight-digit Dutch Chamber of Commerce registration number to look up. Validated before the
/// handler runs, so a handler receiving this can treat it as well formed.
/// </param>
public sealed record CompanyLookupRequest([FromRoute(Name = "kvkNumber")] string KvkNumber);
