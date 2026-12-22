namespace NovaMart.SharedKernel;

// enum: a value type with named constants.
public enum ErrorType { NotFound, Conflict }

// record: a reference type with value equality built in, ideal for small immutable data.
public sealed record Error(ErrorType Type, string Message);

// RESULT PATTERN: expected failures (not found, duplicate) are returned as data.
// Exceptions are kept for unexpected problems, because throwing is expensive.
public class Result
{
    public Error? Error { get; }              // "?" = nullable reference type
    public bool IsSuccess => Error is null;   // expression-bodied, computed property

    protected Result(Error? error) => Error = error;

    public static Result Success() => new(null);
    public static Result Failure(Error error) => new(error);
}

// INHERITANCE + GENERICS: Result<T> is a Result that also carries a value.
public sealed class Result<T> : Result
{
    public T? Value { get; }

    private Result(T? value, Error? error) : base(error) => Value = value;

    // "new" hides the parent's static methods with typed versions.
    public static Result<T> Success(T value) => new(value, null);
    public static new Result<T> Failure(Error error) => new(default, error);
}
