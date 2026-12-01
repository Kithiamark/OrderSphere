using MediatR;
using OrderSphere.Api.Extensions;
using OrderSphere.Application.Common.Security;
using OrderSphere.Application.Orders.Commands.CancelOrder;
using OrderSphere.Application.Orders.Commands.CreateOrder;
using OrderSphere.Application.Orders.Queries.GetOrderById;
using OrderSphere.Application.Orders.Queries.GetOrderSummary;
using OrderSphere.Domain.Orders;

namespace OrderSphere.Api.Endpoints;

public static class OrdersEndpoints
{
    public static RouteGroupBuilder MapOrdersEndpoints(this IEndpointRouteBuilder app)
    {
        // Every order endpoint now requires a valid JWT Bearer token
        var group = app.MapGroup("/api/v1/orders")
            .WithTags("Orders")
            .RequireAuthorization();

        // 1. Create a new Order
        group.MapPost("/", async (
            CreateOrderRequest request,
            ICurrentUser currentUser,
            ISender sender,
            CancellationToken ct) =>
        {
            if (currentUser.CustomerId is null)
            {
                return Results.Unauthorized();
            }

            // Never trust a regular customer's body to impersonate another customer!
            if (!currentUser.IsAdmin &&
                request.CustomerId.HasValue &&
                request.CustomerId.Value != currentUser.CustomerId.Value)
            {
                return OrderSphere.Domain.Common.Result.Failure(OrderErrors.Forbidden).ToHttpResult();
            }

            var targetCustomerId = currentUser.IsAdmin && request.CustomerId.HasValue
                ? request.CustomerId.Value
                : currentUser.CustomerId.Value;

            var command = new CreateOrderCommand(targetCustomerId, request.Currency ?? "USD");
            var result = await sender.Send(command, ct);

            if (result.IsFailure)
            {
                return result.ToHttpResult();
            }

            return Results.Created($"/api/v1/orders/{result.Value}", new { orderId = result.Value });
        })
        .WithName("CreateOrder")
        .WithSummary("Creates a new draft order for the authenticated customer (or target customer if Admin)");

        // 2. Cancel an Order (Ownership verified inside CancelOrderCommandHandler)
        group.MapPost("/{id:guid}/cancel", async (Guid id, CancelOrderRequest request, ISender sender, CancellationToken ct) =>
        {
            var command = new CancelOrderCommand(id, request.Reason);
            var result = await sender.Send(command, ct);

            return result.ToHttpResult();
        })
        .WithName("CancelOrder")
        .WithSummary("Cancels an existing order owned by the caller (or any order if Admin)");

        // 3. Get Order by ID (EF Core Aggregate Graph + Ownership verified inside handler)
        group.MapGet("/{id:guid}", async (Guid id, ISender sender, CancellationToken ct) =>
        {
            var query = new GetOrderByIdQuery(id);
            var result = await sender.Send(query, ct);

            return result.ToHttpResult();
        })
        .WithName("GetOrderById")
        .WithSummary("Retrieves an order and its line items by ID via EF Core");

        // 4. Get Order Summary (Direct SQL query via Connection Pool + Ownership verified inside handler)
        group.MapGet("/{id:guid}/summary", async (Guid id, ISender sender, CancellationToken ct) =>
        {
            var query = new GetOrderSummaryQuery(id);
            var result = await sender.Send(query, ct);

            return result.ToHttpResult();
        })
        .WithName("GetOrderSummary")
        .WithSummary("Retrieves high-performance order summary via raw SQL and connection pool");

        return group;
    }
}

public sealed record CreateOrderRequest(string? Currency, Guid? CustomerId = null);
public sealed record CancelOrderRequest(string Reason);
