namespace VerticalSlice.Sample.Infrastructure.Mediator;

/// <summary>
/// Resolves and invokes the <see cref="IRequestHandler{TRequest, TResponse}"/> registered
/// for the given request type. Endpoints depend on this instead of injecting handlers
/// directly, so adding a new feature requires no Program.cs change.
/// </summary>
public interface IMediator
{
    Task<TResponse> SendAsync<TResponse>(IRequest<TResponse> request, CancellationToken cancellationToken = default);
}
