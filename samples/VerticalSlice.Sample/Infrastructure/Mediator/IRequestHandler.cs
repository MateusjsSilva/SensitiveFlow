namespace VerticalSlice.Sample.Infrastructure.Mediator;

/// <summary>
/// Handles a single <typeparamref name="TRequest"/>. Vertical-slice apps register
/// one handler per feature, keeping request, response, handler, validator, and
/// endpoint colocated in the same file.
/// </summary>
public interface IRequestHandler<TRequest, TResponse>
    where TRequest : IRequest<TResponse>
{
    Task<TResponse> HandleAsync(TRequest request, CancellationToken cancellationToken);
}
