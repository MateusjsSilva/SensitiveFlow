using System.Collections.Concurrent;
using System.Reflection;
using Microsoft.Extensions.DependencyInjection;

namespace VerticalSlice.Sample.Infrastructure.Mediator;

/// <summary>
/// Minimal mediator implementation. Resolves the concrete
/// <see cref="IRequestHandler{TRequest, TResponse}"/> from DI and invokes its
/// <c>HandleAsync</c> method via cached compiled reflection.
/// </summary>
internal sealed class Mediator(IServiceProvider services) : IMediator
{
    private static readonly ConcurrentDictionary<Type, MethodInfo> HandlerInvokeCache = new();

    public Task<TResponse> SendAsync<TResponse>(IRequest<TResponse> request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var requestType = request.GetType();
        var handlerType = typeof(IRequestHandler<,>).MakeGenericType(requestType, typeof(TResponse));
        var handler = services.GetRequiredService(handlerType);

        var handleMethod = HandlerInvokeCache.GetOrAdd(
            handlerType,
            static t => t.GetMethod(nameof(IRequestHandler<IRequest<object>, object>.HandleAsync))
                ?? throw new InvalidOperationException($"Handler type {t.Name} has no HandleAsync method."));

        return (Task<TResponse>)handleMethod.Invoke(handler, [request, cancellationToken])!;
    }
}
