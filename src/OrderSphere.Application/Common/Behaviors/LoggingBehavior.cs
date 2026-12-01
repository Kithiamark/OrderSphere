using System.Diagnostics;
using MediatR;
using Microsoft.Extensions.Logging;
using OrderSphere.Domain.Common;

namespace OrderSphere.Application.Common.Behaviors;

/// <summary>
/// Pipeline behavior for performance tracing and structured logging of all CQRS requests.
/// </summary>
public sealed class LoggingBehavior<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>
    where TRequest : IRequest<TResponse>
    where TResponse : Result
{
    private readonly ILogger<LoggingBehavior<TRequest, TResponse>> _logger;

    public LoggingBehavior(ILogger<LoggingBehavior<TRequest, TResponse>> logger)
    {
        _logger = logger;
    }

    public async Task<TResponse> Handle(
        TRequest request,
        RequestHandlerDelegate<TResponse> next,
        CancellationToken cancellationToken)
    {
        var requestName = typeof(TRequest).Name;
        _logger.LogInformation("Starting request {RequestName}", requestName);

        var stopwatch = Stopwatch.StartNew();
        var response = await next();
        stopwatch.Stop();

        if (response.IsFailure)
        {
            _logger.LogWarning(
                "Request {RequestName} failed with error {ErrorCode}: {ErrorDescription} in {ElapsedMs}ms",
                requestName,
                response.Error.Code,
                response.Error.Description,
                stopwatch.ElapsedMilliseconds);
        }
        else
        {
            _logger.LogInformation(
                "Completed request {RequestName} successfully in {ElapsedMs}ms",
                requestName,
                stopwatch.ElapsedMilliseconds);
        }

        return response;
    }
}
