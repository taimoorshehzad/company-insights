using FluentValidation;

namespace CompanyInsights.Api.Validation;

/// <summary>
/// Runs FluentValidation over one bound request argument before the endpoint handler sees it.
/// </summary>
/// <typeparam name="TRequest">The bound request type to validate.</typeparam>
/// <remarks>
/// A filter rather than a check inside each handler, because a filter cannot be forgotten on a new
/// endpoint the way an opening <c>if</c> can, and because it runs before the handler body — which
/// is what makes "validate before any outbound call" structural rather than a habit.
/// </remarks>
internal sealed class ValidationEndpointFilter<TRequest> : IEndpointFilter
    where TRequest : class
{
    private readonly IValidator<TRequest> _validator;

    /// <summary>
    /// Initialises the filter.
    /// </summary>
    /// <param name="validator">The validator for <typeparamref name="TRequest"/>.</param>
    public ValidationEndpointFilter(IValidator<TRequest> validator) => _validator = validator;

    /// <summary>
    /// Validates the request and short-circuits with a 400 when it does not hold up.
    /// </summary>
    /// <param name="context">The invocation being filtered.</param>
    /// <param name="next">The rest of the pipeline, including the handler.</param>
    /// <returns>
    /// A <c>ValidationProblem</c> result when validation fails, otherwise whatever the handler
    /// returned.
    /// </returns>
    /// <exception cref="InvalidOperationException">
    /// The endpoint has no argument of type <typeparamref name="TRequest"/>. That is a wiring
    /// mistake rather than a bad request, and silently skipping validation would hide it.
    /// </exception>
    public async ValueTask<object?> InvokeAsync(
        EndpointFilterInvocationContext context,
        EndpointFilterDelegate next)
    {
        var request = context.Arguments.OfType<TRequest>().FirstOrDefault()
            ?? throw new InvalidOperationException(
                $"The endpoint takes no {typeof(TRequest).Name} argument, so "
                + $"{nameof(ValidationEndpointFilter<TRequest>)} has nothing to validate.");

        var result = await _validator.ValidateAsync(request, context.HttpContext.RequestAborted);

        if (result.IsValid)
        {
            return await next(context);
        }

        // ValidationProblem produces a ProblemDetails body with an errors dictionary, which is the
        // shape the rest of this API's failures already use.
        return Results.ValidationProblem(result.ToDictionary());
    }
}
