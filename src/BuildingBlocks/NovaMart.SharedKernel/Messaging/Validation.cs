namespace NovaMart.SharedKernel.Messaging;

public interface IValidator<in T>
{
    IEnumerable<string> Validate(T instance); // IEnumerable: the minimum a caller needs to loop
}

// CUSTOM EXCEPTION: inherits from Exception and carries the list of problems.
public sealed class RequestValidationException(IReadOnlyList<string> errors)
    : Exception("Validation failed")
{
    public IReadOnlyList<string> Errors { get; } = errors;
}
