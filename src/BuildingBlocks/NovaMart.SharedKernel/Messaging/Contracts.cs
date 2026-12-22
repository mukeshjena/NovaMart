namespace NovaMart.SharedKernel.Messaging;

// CQRS (Command Query Responsibility Segregation):
// a COMMAND changes data, a QUERY only reads it. Each has its own handler.
public interface IRequest<TResponse>;
public interface ICommand<TResponse> : IRequest<TResponse>;
public interface IQuery<TResponse> : IRequest<TResponse>;

// SOLID - SRP (Single Responsibility): one handler class does exactly one use case.
public interface IRequestHandler<in TRequest, TResponse> where TRequest : IRequest<TResponse>
{
    Task<TResponse> HandleAsync(TRequest request, CancellationToken ct);
}

// DECORATOR / CHAIN OF RESPONSIBILITY: behaviours wrap every handler (logging, validation).
public interface IPipelineBehavior<in TRequest, TResponse> where TRequest : IRequest<TResponse>
{
    Task<TResponse> HandleAsync(TRequest request, Func<Task<TResponse>> next, CancellationToken ct);
}

// MEDIATOR PATTERN: the controller talks only to the dispatcher, never to a handler directly.
public interface IDispatcher
{
    Task<TResponse> SendAsync<TResponse>(IRequest<TResponse> request, CancellationToken ct); // GENERIC METHOD
}
