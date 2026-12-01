namespace OrderSphere.Application.Orders.DTOs;

/// <summary>
/// High-performance read model populated directly via SQL Stored Procedure / raw SQL query.
/// Bypasses domain entity loading and change tracking for maximum throughput.
/// </summary>
public sealed record OrderSummaryDto(
    Guid OrderId,
    Guid CustomerId,
    string Status,
    decimal TotalPrice,
    string Currency,
    int ItemCount,
    DateTime CreatedAtUtc
);
