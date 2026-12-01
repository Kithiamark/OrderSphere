namespace OrderSphere.Application.Orders.DTOs;

public sealed record OrderResponse(
    Guid Id,
    Guid CustomerId,
    string Status,
    decimal TotalPrice,
    string Currency,
    DateTime CreatedAtUtc,
    DateTime? UpdatedAtUtc,
    string? CancellationReason,
    IReadOnlyList<OrderItemResponse> Items
);
