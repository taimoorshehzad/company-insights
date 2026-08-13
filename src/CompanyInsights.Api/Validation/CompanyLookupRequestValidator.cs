using CompanyInsights.Api.Models;
using FluentValidation;

namespace CompanyInsights.Api.Validation;

/// <summary>
/// Checks that a KVK number is well formed before anything is done with it.
/// </summary>
/// <remarks>
/// One validator for both endpoints, matching the single <see cref="CompanyLookupRequest"/> they
/// share. The point of running it in an endpoint filter is that a malformed number is answered from
/// this service without an outbound call: the register cannot say anything useful about a number
/// that could never have been issued, so asking it would spend a request to learn nothing.
/// </remarks>
public sealed class CompanyLookupRequestValidator : AbstractValidator<CompanyLookupRequest>
{
    /// <summary>
    /// A KVK number is exactly eight digits, with no separators and no other characters.
    /// </summary>
    /// <remarks>
    /// Anchored at both ends so that a longer string containing eight digits is rejected rather
    /// than partially matched.
    /// </remarks>
    private const string KvkNumberPattern = "^[0-9]{8}$";

    /// <summary>
    /// Builds the rules for a company lookup.
    /// </summary>
    public CompanyLookupRequestValidator() =>
        RuleFor(request => request.KvkNumber)
            // Stops at the first failure so that a missing number is reported as missing rather
            // than also as malformed, which would be two complaints about one mistake.
            .Cascade(CascadeMode.Stop)
            .NotEmpty()
            .WithMessage("A KVK number is required.")
            .Matches(KvkNumberPattern)
            .WithMessage("A KVK number is exactly 8 digits.");
}
