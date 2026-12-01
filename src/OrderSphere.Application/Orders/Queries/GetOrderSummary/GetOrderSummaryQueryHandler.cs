using System.Data;
using System.Data.Common;
using OrderSphere.Application.Common.Data;
using OrderSphere.Application.Common.Messaging;
using OrderSphere.Application.Common.Security;
using OrderSphere.Application.Orders.DTOs;
using OrderSphere.Domain.Common;
using OrderSphere.Domain.Orders;

namespace OrderSphere.Application.Orders.Queries.GetOrderSummary;

/// <summary>
/// Executes a direct SQL query (simulating Stored Procedure behavior across ADO.NET)
/// with parameterized queries to prevent SQL Injection, pulling a connection from the pool.
/// </summary>
public sealed class GetOrderSummaryQueryHandler
    : IQueryHandler<GetOrderSummaryQuery, OrderSummaryDto>
{
    private readonly ISqlConnectionFactory _sqlConnectionFactory;
    private readonly ICurrentUser _currentUser;

    public GetOrderSummaryQueryHandler(
        ISqlConnectionFactory sqlConnectionFactory,
        ICurrentUser currentUser)
    {
        _sqlConnectionFactory = sqlConnectionFactory;
        _currentUser = currentUser;
    }

    public async Task<Result<OrderSummaryDto>> Handle(
        GetOrderSummaryQuery request,
        CancellationToken cancellationToken)
    {
        // 1. Check out a pooled connection from the connection pool
        await using DbConnection connection = _sqlConnectionFactory.CreateConnection();
        if (connection.State != ConnectionState.Open)
        {
            await connection.OpenAsync(cancellationToken);
        }

        // 2. Prepare the parameterized command (equivalent to calling a Stored Procedure: sp_GetOrderSummary)
        // Uses parameterized @OrderId to prevent SQL Injection
        // Aggregates OrderItems to calculate TotalPrice and ItemCount dynamically in SQL!
        const string sql = """
            SELECT 
                o.Id AS OrderId,
                o.CustomerId,
                o.Status,
                COALESCE(SUM(i.UnitPrice * i.Quantity), 0) AS TotalPrice,
                o.Currency,
                COUNT(i.Id) AS ItemCount,
                o.CreatedAtUtc
            FROM Orders o
            LEFT JOIN OrderItems i ON o.Id = i.OrderId
            WHERE o.Id = @OrderId
            GROUP BY o.Id, o.CustomerId, o.Status, o.Currency, o.CreatedAtUtc;
            """;

        await using DbCommand command = connection.CreateCommand();
        command.CommandText = sql;
        command.CommandType = CommandType.Text;

        DbParameter param = command.CreateParameter();
        param.ParameterName = "@OrderId";
        param.Value = request.OrderId;
        command.Parameters.Add(param);

        // 3. Stream data using DbDataReader (ultra-fast, zero EF tracking overhead)
        await using DbDataReader reader = await command.ExecuteReaderAsync(cancellationToken);

        if (!await reader.ReadAsync(cancellationToken))
        {
            return Result.Failure<OrderSummaryDto>(OrderErrors.NotFound);
        }

        var summary = new OrderSummaryDto(
            OrderId: Guid.Parse(reader.GetString(reader.GetOrdinal("OrderId"))),
            CustomerId: Guid.Parse(reader.GetString(reader.GetOrdinal("CustomerId"))),
            Status: reader.GetString(reader.GetOrdinal("Status")),
            TotalPrice: Convert.ToDecimal(reader.GetValue(reader.GetOrdinal("TotalPrice"))),
            Currency: reader.GetString(reader.GetOrdinal("Currency")),
            ItemCount: Convert.ToInt32(reader.GetValue(reader.GetOrdinal("ItemCount"))),
            CreatedAtUtc: DateTime.Parse(reader.GetString(reader.GetOrdinal("CreatedAtUtc")))
        );

        // Ownership Authorization: only the owning customer or an Admin may read this summary
        if (!_currentUser.IsAdmin && _currentUser.CustomerId != summary.CustomerId)
        {
            return Result.Failure<OrderSummaryDto>(OrderErrors.Forbidden);
        }

        // When connection is disposed, it is RETURNED to the pool, NOT destroyed.
        return Result.Success(summary);
    }
}
