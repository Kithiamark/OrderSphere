using MediatR;
using OrderSphere.Domain.Common;

namespace OrderSphere.Application.Common.Messaging;

/// <summary>
/// Represents a CQRS Command that modifies system state and returns a void Result.
/// </summary>
public interface ICommand : IRequest<Result>
{
}

/// <summary>
/// Represents a CQRS Command that modifies system state and returns a typed Result<TResponse>.
/// </summary>
public interface ICommand<TResponse> : IRequest<Result<TResponse>>
{
}

/// <summary>
/// Handles a command without a return payload.
/// </summary>
public interface ICommandHandler<in TCommand> : IRequestHandler<TCommand, Result>
    where TCommand : ICommand
{
}

/// <summary>
/// Handles a command that returns a typed payload.
/// </summary>
public interface ICommandHandler<in TCommand, TResponse> : IRequestHandler<TCommand, Result<TResponse>>
    where TCommand : ICommand<TResponse>
{
}
