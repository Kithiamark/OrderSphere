# 06. Structured Logging & Observability (JSON Logs / Kibana)

> **Implementation Note**: `OrderSphere` uses .NET 9's built-in high-performance JSON console logger (`builder.Logging.AddJsonConsole(...)`) with `ILogger` semantic templates and `ILogger.BeginScope(...)` — zero external NuGet dependencies required. In larger deployments, **Serilog** plugs into the exact same `ILogger` interface if you need rich sinks (files, Seq, Elasticsearch direct sink), while in Docker/Kubernetes shipping stdout JSON via Fluent Bit or Filebeat to Elasticsearch/Kibana is the standard approach.

> **The Donkey & Soup Analogy**:
> Imagine you run a medical clinic.
> - **Unstructured Logging (Scribbling random notes)**:
>   A doctor writes on a napkin: *"Patient John felt sick on Tuesday at 4pm and took some aspirin."*
>   When the medical board investigates 10,000 patients, nobody can find John's napkin. You cannot ask: *"How many patients took aspirin this month?"* because it's just unstructured prose.
> - **Structured Logging (A Medical Chart with Form Fields)**:
>   Every entry has discrete boxes:
>   `PatientId: John`, `Symptom: Fever`, `Medication: Aspirin`, `DosageMg: 500`.
>   Now, a computer can search 1,000,000 records in 5 milliseconds.

---

## 1. Unstructured vs Structured Logging in C#

In beginner tutorials, people write:
```csharp
// ❌ WRONG: String Interpolation destroys the data structure!
_logger.LogInformation($"Created order {orderId} for customer {customerId} with total {total}");
```

### Why is string interpolation bad for production logging?
The C# compiler evaluates the string **before** handing it to the logger.
The output text is:
`Created order e6f2b1 for customer c91a2 with total 250.00`
- To Elasticsearch, Kibana, Datadog, or AWS CloudWatch, this is just a single arbitrary string.
- You **CANNOT** run queries like:
  - `total > 1000` (it doesn't know 250.00 is a number!)
  - `customerId: c91a2` (it doesn't know c91a2 is a customer!)

### The Modern Way: Semantic Message Templates ✅
```csharp
// ✅ RIGHT: Named message template placeholders!
_logger.LogInformation(
    "Created order {OrderId} for customer {CustomerId} with total {Total}",
    orderId,
    customerId,
    total);
```
Look at what ASP.NET / Serilog outputs to stdout in JSON format:
```json
{
  "@timestamp": "2026-11-30T19:30:15.123Z",
  "level": "Information",
  "message": "Created order e6f2b1 for customer c91a2 with total 250.00",
  "OrderId": "e6f2b1",
  "CustomerId": "c91a2",
  "Total": 250.00
}
```
Now in **Kibana**:
- You can filter: `Total > 500 AND CustomerId: c91a2`
- You can create real-time charts: *"Total Revenue per Hour"* by summing `Total`.
- You can alert your on-call engineer when `level: Error` exceeds 10 per minute.

---

## 2. Distributed Request Tracing with Correlation IDs

In a busy production API, 2,000 users are hitting endpoints simultaneously.
Their log lines get written to the console at the exact same millisecond:

```
[INFO] Starting order creation...
[INFO] User logged in...
[INFO] SQL Query: SELECT * FROM Orders...
[WARN] Payment declined!
[INFO] SQL Query: INSERT INTO Users...
```
Which order had its payment declined? Which user logged in? It's impossible to tell because the lines are mixed together!

### The Solution: [CorrelationIdMiddleware.cs](file:///home/kithia/Documents/antigravity/goofy-bardeen/src/OrderSphere.Api/Middleware/CorrelationIdMiddleware.cs)

A **Correlation ID** is a unique tracking number attached to an HTTP request the moment it touches your server.

Look at how we wrote it in C#:
```csharp
public sealed class CorrelationIdMiddleware
{
    private const string CorrelationIdHeaderName = "X-Correlation-ID";
    private readonly RequestDelegate _next;
    private readonly ILogger<CorrelationIdMiddleware> _logger;

    public CorrelationIdMiddleware(RequestDelegate next, ILogger<CorrelationIdMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        // 1. Grab X-Correlation-ID from request header (if sent by mobile app/gateway),
        // or generate a new unique 32-character GUID string
        string correlationId = context.Request.Headers.TryGetValue(CorrelationIdHeaderName, out var values) &&
                               !string.IsNullOrWhiteSpace(values.FirstOrDefault())
            ? values.FirstOrDefault()!
            : Guid.NewGuid().ToString("N");

        // 2. Put the Correlation ID in the Response Header!
        // If an error happens, the mobile app or frontend sees this ID and displays:
        // "Oops! Something went wrong. Support Reference: [CorrelationId]"
        context.Response.Headers.TryAdd(CorrelationIdHeaderName, correlationId);

        // 3. PUSH INTO AMBIENT LOGGING SCOPE
        // Every log line emitted downstream (MediatR, EF Core SQL, exception handlers)
        // automatically inherits these dictionary properties!
        using (_logger.BeginScope(new Dictionary<string, object>
        {
            ["CorrelationId"] = correlationId,
            ["TraceId"] = context.TraceIdentifier,
            ["RequestMethod"] = context.Request.Method,
            ["RequestPath"] = context.Request.Path.Value ?? string.Empty
        }))
        {
            await _next(context); // Passes control to the next middleware and endpoints
        }
    }
}
```

---

## 3. High-Performance JSON Console in `Program.cs`

In [Program.cs](file:///home/kithia/Documents/antigravity/goofy-bardeen/src/OrderSphere.Api/Program.cs), we enabled .NET's built-in high-performance JSON console formatter:

```csharp
builder.Logging.ClearProviders();
builder.Logging.AddJsonConsole(options =>
{
    options.IncludeScopes = true; // Includes CorrelationId and RequestPath!
    options.TimestampFormat = "yyyy-MM-ddTHH:mm:ss.fffZ";
    options.UseUtcTimestamp = true;
});
```

### Why is this ideal for Docker & Kubernetes?
- Container best practices dictate that apps write pure JSON to `stdout`.
- Docker or Kubernetes log-forwarders (FluentBit, Logstash, Vector) collect the stdout stream and pump it straight into **Elasticsearch & Kibana**.
- The app doesn't waste CPU or file locks writing to slow local disk log files!

---

## 4. How to Test It in Integration Tests

Look at [CorrelationIdTests.cs](file:///home/kithia/Documents/antigravity/goofy-bardeen/tests/OrderSphere.IntegrationTests/CorrelationIdTests.cs):
```csharp
[Fact]
public async Task Request_WithCustomCorrelationHeader_PropagatesCorrelationIdBack()
{
    // Arrange: Create HTTP request with custom correlation header
    const string customId = "trace-order-12345";
    using var request = new HttpRequestMessage(HttpMethod.Get, "/api/v1/orders/00000000-0000-0000-0000-000000000000");
    request.Headers.Add("X-Correlation-ID", customId);

    // Act: Send request through WebApplicationFactory
    var response = await _client.SendAsync(request);

    // Assert: Verify server echoed the same correlation ID back
    response.Headers.GetValues("X-Correlation-ID").First().Should().Be(customId);
}
```
