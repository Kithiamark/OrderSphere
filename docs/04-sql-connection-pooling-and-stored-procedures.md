# 04. SQL, Connection Pooling & Stored Procedures

> **The Donkey & Soup Analogy**:
> Imagine a popular soup kitchen with 500 customers arriving every hour.
> - **Without a Connection Pool**: Every time a customer asks for soup, the kitchen calls a construction company, builds a brand-new dining hall with plumbing and electricity, serves the customer one bowl of soup (2 minutes), and then demolishes the building with a wrecking ball.
>   - *Result*: Construction costs are astronomical, customers wait 3 hours in line, and the city runs out of building permits.
> - **With a Connection Pool**: The kitchen maintains a dining hall with 20 pre-built tables and clean spoons (**the pool**).
>   - Customer sits at table #4, eats soup in 2 minutes, steps out.
>   - The table is wiped down and the next customer sits down immediately.
>   - *Result*: Instant service (0.1ms).

---

## 1. What is Connection Pooling Under the Hood?

When your C# program talks to a database (SQL Server, PostgreSQL, SQLite, MySQL), it must establish a **TCP Connection**:
1. Perform DNS lookup for the database hostname.
2. Complete TCP 3-way handshake (`SYN` -> `SYN-ACK` -> `ACK`).
3. Complete TLS cryptographic handshake (certificate validation and key exchange).
4. Perform user authentication (verify password and database access privileges).
5. Allocate database backend process memory and session parameters.

This whole process takes between **30ms and 200ms**.
If your API handles 1,000 requests per second and opens a raw connection for every request, your database server will hit **100% CPU usage** purely handling handshakes and crash from connection exhaustion.

### How ADO.NET Connection Pooling Fixes This
When you use ADO.NET in .NET (which EF Core, Dapper, and raw SQL all use under the hood), connection pooling is enabled **by default**.

Look at how you configure it in a connection string:
```
Server=ordersphere-db;Database=orderspheredb;Minimum Pool Size=10;Maximum Pool Size=100;Pooling=true;
```
- **`Minimum Pool Size=10`**: At application startup, .NET immediately opens 10 connections and keeps them warm in memory.
- **`Maximum Pool Size=100`**: Under heavy load, .NET allows up to 100 simultaneous connections. If request #101 arrives, it waits in an ultra-fast queue until one of the 100 is returned.
- **`await using var connection = factory.CreateConnection()`**:
  - Does NOT create a new TCP socket! It checks out an idle, warm connection from the pool.
- **`connection.DisposeAsync()` / `await using`**:
  - Does NOT disconnect or destroy the socket! It returns the connection back to the pool, ready for the next request.

---

## 2. When to Use EF Core vs Raw SQL vs Stored Procedures

In professional .NET development, you should not choose "only EF Core" or "only SQL". You choose the right tool for the job:

| Approach | How it Works | Pros | Cons | When to Use It |
| :--- | :--- | :--- | :--- | :--- |
| **EF Core (LINQ)** | Translates C# expressions into SQL queries automatically. | Strongly typed, tracks changes, manages foreign key navigation, enforces domain events. | High memory overhead (Change Tracker), slower for complex aggregations. | **Domain Aggregates, Writes, Business logic transactions.** |
| **Dapper (Micro-ORM)** | You write SQL string; Dapper maps columns to C# object properties. | Blazing fast, zero change-tracking memory waste. | You must write SQL manually, no change tracking. | **Standard read queries and search listings.** |
| **Raw ADO.NET (`DbCommand` + `DbDataReader`)** | You write SQL and read row-by-row directly from the network stream. | Absolute maximum performance, zero intermediate allocations, supports Stored Procedures. | More boilerplate code to read columns. | **Stored procedures, bulk exports, streaming millions of rows.** |

---

## 3. How to Write High-Performance SQL in C# (Step-by-Step)

Let's dissect the exact implementation we built in [GetOrderSummaryQueryHandler.cs](file:///home/kithia/Documents/antigravity/goofy-bardeen/src/OrderSphere.Application/Orders/Queries/GetOrderSummary/GetOrderSummaryQueryHandler.cs).

### Step 1: The Factory Interface in Application Layer
Look at [ISqlConnectionFactory.cs](file:///home/kithia/Documents/antigravity/goofy-bardeen/src/OrderSphere.Application/Common/Data/ISqlConnectionFactory.cs):
```csharp
public interface ISqlConnectionFactory
{
    DbConnection CreateConnection();
}
```
Why an interface? So the Application layer never depends on a specific database library (SQLite vs PostgreSQL vs SQL Server)!

### Step 2: The Infrastructure Implementation
Look at [SqliteConnectionFactory.cs](file:///home/kithia/Documents/antigravity/goofy-bardeen/src/OrderSphere.Infrastructure/Data/SqliteConnectionFactory.cs):
```csharp
public sealed class SqliteConnectionFactory : ISqlConnectionFactory
{
    private readonly string _connectionString;

    public SqliteConnectionFactory(IConfiguration configuration)
    {
        _connectionString = configuration.GetConnectionString("Database")
            ?? "Data Source=ordersphere.db;Pooling=true;";
    }

    public DbConnection CreateConnection()
    {
        return new SqliteConnection(_connectionString);
    }
}
```

### Step 3: Executing the Query Safely in the Handler
```csharp
public async Task<Result<OrderSummaryDto>> Handle(GetOrderSummaryQuery request, CancellationToken ct)
{
    // 1. Checkout a pooled connection
    await using DbConnection connection = _sqlConnectionFactory.CreateConnection();
    if (connection.State != ConnectionState.Open)
    {
        await connection.OpenAsync(ct);
    }

    // 2. The Raw SQL Query (or calling a Stored Procedure)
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

    // 3. PARAMETERIZATION: Immune to SQL Injection!
    DbParameter param = command.CreateParameter();
    param.ParameterName = "@OrderId";
    param.Value = request.OrderId;
    command.Parameters.Add(param);

    // 4. Stream data using DbDataReader
    await using DbDataReader reader = await command.ExecuteReaderAsync(ct);

    if (!await reader.ReadAsync(ct))
    {
        return Result.Failure<OrderSummaryDto>(OrderErrors.NotFound);
    }

    // 5. Map directly into a flat DTO
    var summary = new OrderSummaryDto(
        OrderId: Guid.Parse(reader.GetString(reader.GetOrdinal("OrderId"))),
        CustomerId: Guid.Parse(reader.GetString(reader.GetOrdinal("CustomerId"))),
        Status: reader.GetString(reader.GetOrdinal("Status")),
        TotalPrice: Convert.ToDecimal(reader.GetValue(reader.GetOrdinal("TotalPrice"))),
        Currency: reader.GetString(reader.GetOrdinal("Currency")),
        ItemCount: Convert.ToInt32(reader.GetValue(reader.GetOrdinal("ItemCount"))),
        CreatedAtUtc: DateTime.Parse(reader.GetString(reader.GetOrdinal("CreatedAtUtc")))
    );

    return Result.Success(summary);
}
```

---

## 4. SQL Deep Dive: Why Did We Write the Query That Way?

1. **Why `LEFT JOIN` instead of `INNER JOIN`?**
   - An `INNER JOIN` only returns rows where both sides match. If an Order was just created and has 0 items, an `INNER JOIN` completely hides the order from the result!
   - A `LEFT JOIN` guarantees the Order is always returned, even with 0 items.
2. **Why `COALESCE(...)`?**
   - When an order has 0 items, `SUM(UnitPrice * Quantity)` returns SQL `NULL`.
   - In C#, reading `NULL` into a `decimal` throws a runtime exception.
   - `COALESCE(SUM(...), 0)` tells the database engine: *"If the sum is NULL, give me 0 instead."*
3. **Why `@OrderId` Parameter instead of string concatenation?**
   - **Never write:** `$"WHERE o.Id = '{request.OrderId}'"`
   - If an attacker sends: `' OR '1'='1' --`, the query returns every customer's private orders!
   - With `command.Parameters.Add(...)`, the database treats the parameter as raw binary data, completely impossible to execute as SQL code.

---

## 5. What is a Stored Procedure?

A **Stored Procedure** is a SQL script saved and compiled directly on the database engine.
In SQL Server or PostgreSQL:
```sql
CREATE PROCEDURE sp_GetOrderSummary(IN p_OrderId UUID)
BEGIN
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
    WHERE o.Id = p_OrderId
    GROUP BY o.Id, o.CustomerId, o.Status, o.Currency, o.CreatedAtUtc;
END;
```

### How to call that Stored Procedure in C#?
You only change two lines in your handler:
```csharp
command.CommandText = "sp_GetOrderSummary";
command.CommandType = CommandType.StoredProcedure; // Tells ADO.NET it's a sproc!
```
- The database pre-compiles and optimizes the execution plan on the database server.
- The web API only sends the procedure name and the parameter across the network, reducing network traffic and latency.
