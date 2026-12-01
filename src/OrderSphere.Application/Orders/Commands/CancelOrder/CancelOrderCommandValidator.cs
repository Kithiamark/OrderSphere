using FluentValidation;

namespace OrderSphere.Application.Orders.Commands.CancelOrder;

/// <summary>
/// The Security Guard: checks if the OrderId or Reason is empty
/// before letting the request reach the worker.
/// </summary>
public sealed class CancelOrderCommandValidator : AbstractValidator<CancelOrderCommand>
{
    public CancelOrderCommandValidator()
    {
        RuleFor(x => x.OrderId)
            .NotEmpty()
            .WithMessage("OrderId cannot be empty.");

        RuleFor(x => x.Reason)
            .NotEmpty()
            .WithMessage("A reason must be provided to cancel an order.")
            .MaximumLength(500)
            .WithMessage("Cancellation reason cannot exceed 500 characters.");
    }
}
