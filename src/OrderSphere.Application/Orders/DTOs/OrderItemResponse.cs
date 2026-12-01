namespace OrderSphere.Application.Orders.DTOs;

public sealed record OrderItemResponse(
    Guid Id,
    string Sku,
    decimal UnitPrice,
    int Quantity,
    decimal LineTotal
);
