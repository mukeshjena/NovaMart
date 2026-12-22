using System.Collections.Concurrent;

namespace NovaMart.SharedKernel.Messaging;

// A small hand-written version of what the MediatR library does.
// "sealed": nobody can inherit from this class.
public sealed class Dispatcher(IServiceProvider provider) : IDispatcher // primary constructor
{
    // ConcurrentDictionary is a thread-safe Dictionary. Reflection is slow, so we cache it.
    private static readonly ConcurrentDictionary<Type, object> Wrappers = new();

    public Task<TResponse> SendAsync<TResponse>(IRequest<TResponse> request, CancellationToken ct)
    {
        // REFLECTION: build HandlerWrapper<ConcreteRequest, TResponse> at runtime.
        var wrapper = (HandlerWrapper<TResponse>)Wrappers.GetOrAdd(
            request.GetType(),
            static (requestType, responseType) => Activator.CreateInstance(
                typeof(HandlerWrapper<,>).MakeGenericType(requestType, responseType))!,
            typeof(TResponse));

        return wrapper.HandleAsync(request, provider, ct);
    }

    private abstract class HandlerWrapper<TResponse>
    {
        public abstract Task<TResponse> HandleAsync(
            IRequest<TResponse> request, IServiceProvider provider, CancellationToken ct);
    }

    private sealed class HandlerWrapper<TRequest, TResponse> : HandlerWrapper<TResponse>
        where TRequest : IRequest<TResponse>
    {
        public override Task<TResponse> HandleAsync(
            IRequest<TResponse> request, IServiceProvider provider, CancellationToken ct)
        {
            var typed = (TRequest)request; // explicit cast from the interface to the real type

            // DEPENDENCY INJECTION: the container gives us the handler and the behaviours.
            // "as" returns null instead of throwing when the cast fails.
            var handler = provider.GetService(typeof(IRequestHandler<TRequest, TResponse>))
                as IRequestHandler<TRequest, TResponse>
                ?? throw new InvalidOperationException($"No handler for {typeof(TRequest).Name}");

            var behaviors = (IEnumerable<IPipelineBehavior<TRequest, TResponse>>)
                provider.GetService(typeof(IEnumerable<IPipelineBehavior<TRequest, TResponse>>))!;

            // DELEGATE + LAMBDA + CLOSURE: start with the handler, then wrap it layer by layer.
            Func<Task<TResponse>> next = () => handler.HandleAsync(typed, ct);
            foreach (var behavior in behaviors.Reverse())
            {
                var inner = next; // copy, so each lambda captures its own "inner"
                next = () => behavior.HandleAsync(typed, inner, ct);
            }

            return next();
        }
    }
}
