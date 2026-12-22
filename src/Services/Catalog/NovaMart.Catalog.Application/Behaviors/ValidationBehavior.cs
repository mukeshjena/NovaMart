using NovaMart.SharedKernel.Messaging;

namespace NovaMart.Catalog.Application.Behaviors;

public sealed class ValidationBehavior<TRequest, TResponse>(IEnumerable<IValidator<TRequest>> validators)
    : IPipelineBehavior<TRequest, TResponse> where TRequest : IRequest<TResponse>
{
    public Task<TResponse> HandleAsync(TRequest request, Func<Task<TResponse>> next, CancellationToken ct)
    {
        // LINQ SelectMany flattens many lists of errors into one.
        var errors = validators.SelectMany(v => v.Validate(request)).ToList();

        return errors.Count == 0 ? next() : throw new RequestValidationException(errors);
    }
}
