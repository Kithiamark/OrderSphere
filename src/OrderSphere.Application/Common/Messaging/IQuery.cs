using MediatR;
using OrderSphere.Domain.Common;

namespace OrderSphere.Application.Common.Messaging;

/// <summary>
/// Represents a CQRS Query that reads data without mutating state.
/// </summary>
public interface IQuery<TResponse> : IRequest<Result<TResponse>>
{
}

/// <summary>
/// Handles a query and returns a typed Result<TResponse>.
/// </summary>
public interface IQueryHandler<in TQuery, TResponse> : IRequestHandler<TQuery, Result<TResponse>>
    where TQuery : IQuery<TResponse>
{
}
