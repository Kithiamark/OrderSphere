using OrderSphere.Domain.Common;

namespace OrderSphere.Domain.Orders;

public static class OrderErrors
{
    public static readonly Error NotFound =
        Error.NotFound("Order.NotFound", "The order with the specified ID was not found.");

    public static readonly Error CannotModifyNonDraft =
        Error.Conflict("Order.CannotModifyNonDraft", "Items can only be added or modified on draft orders.");

    public static readonly Error EmptyOrder =
        Error.Validation("Order.EmptyOrder", "An order must contain at least one item to be submitted.");

    public static readonly Error NotSubmitted =
        Error.Conflict("Order.NotSubmitted", "Only submitted orders can be marked as paid.");

    public static readonly Error NotPaid =
        Error.Conflict("Order.NotPaid", "Only paid orders can be shipped.");

    public static readonly Error AlreadyCancelled =
        Error.Conflict("Order.AlreadyCancelled", "The order is already cancelled.");

    public static readonly Error CannotCancelShipped =
        Error.Conflict("Order.CannotCancelShipped", "Orders that have already shipped cannot be cancelled.");

    public static readonly Error CurrencyMismatch =
        Error.Validation("Order.CurrencyMismatch", "The item's currency does not match the order's currency.");

    public static readonly Error Forbidden =
        Error.Forbidden("Order.Forbidden", "You do not have permission to access or modify this order.");
}
