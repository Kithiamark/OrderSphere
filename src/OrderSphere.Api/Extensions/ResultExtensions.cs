using OrderSphere.Domain.Common;

namespace OrderSphere.Api.Extensions;

/// <summary>
/// Extension methods to translate Domain/Application Result objects
/// into RFC 7807 Problem Details HTTP responses.
/// </summary>
public static class ResultExtensions
{
    public static IResult ToHttpResult(this Result result)
    {
        if (result.IsSuccess)
        {
            return Results.Ok();
        }

        return MapError(result.Error);
    }

    public static IResult ToHttpResult<TValue>(this Result<TValue> result)
    {
        if (result.IsSuccess)
        {
            return Results.Ok(result.Value);
        }

        return MapError(result.Error);
    }

    private static IResult MapError(Error error)
    {
        var statusCode = error.Code switch
        {
            var code when code.Contains("Unauthorized", StringComparison.OrdinalIgnoreCase)
                => StatusCodes.Status401Unauthorized,

            var code when code.Contains("Forbidden", StringComparison.OrdinalIgnoreCase)
                => StatusCodes.Status403Forbidden,

            var code when code.Contains("NotFound", StringComparison.OrdinalIgnoreCase)
                => StatusCodes.Status404NotFound,

            var code when code.Contains("Conflict", StringComparison.OrdinalIgnoreCase) ||
                          code.Contains("Cannot", StringComparison.OrdinalIgnoreCase) ||
                          code.Contains("Already", StringComparison.OrdinalIgnoreCase)
                => StatusCodes.Status409Conflict,

            _ => StatusCodes.Status400BadRequest
        };

        return Results.Problem(
            statusCode: statusCode,
            title: error.Code,
            detail: error.Description,
            extensions: new Dictionary<string, object?>
            {
                { "errorCode", error.Code }
            });
    }
}
