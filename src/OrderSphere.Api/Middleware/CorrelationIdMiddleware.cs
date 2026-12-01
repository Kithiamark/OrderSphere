namespace OrderSphere.Api.Middleware;

/// <summary>
/// Intercepts every incoming HTTP request and attaches a unique Correlation ID (X-Correlation-ID).
/// Enriches the Microsoft.Extensions.Logging scope so that every log entry generated
/// during this HTTP request automatically inherits the Correlation ID for Kibana / OpenTelemetry search.
/// </summary>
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
        // 1. Check if client sent an X-Correlation-ID header, otherwise generate a new one
        string correlationId = context.Request.Headers.TryGetValue(CorrelationIdHeaderName, out var headerValues) &&
                               !string.IsNullOrWhiteSpace(headerValues.FirstOrDefault())
            ? headerValues.FirstOrDefault()!
            : Guid.NewGuid().ToString("N");

        // 2. Attach Correlation ID to response headers so the caller can quote it when reporting issues
        context.Response.Headers.TryAdd(CorrelationIdHeaderName, correlationId);

        // 3. Push CorrelationId and RequestPath into the ambient logging scope
        // Every log message (MediatR, EF Core, Controller/Endpoint) emitted during this request
        // will have these properties attached as structured JSON fields for Kibana.
        using (_logger.BeginScope(new Dictionary<string, object>
        {
            ["CorrelationId"] = correlationId,
            ["TraceId"] = context.TraceIdentifier,
            ["RequestMethod"] = context.Request.Method,
            ["RequestPath"] = context.Request.Path.Value ?? string.Empty
        }))
        {
            await _next(context);
        }
    }
}
