namespace VerticalSlice.Sample.Infrastructure.Mediator;

/// <summary>
/// Marker for a request whose handler returns <typeparamref name="TResponse"/>.
/// Each feature defines its own request type, paired 1:1 with a single handler.
/// </summary>
public interface IRequest<TResponse>
{
}
