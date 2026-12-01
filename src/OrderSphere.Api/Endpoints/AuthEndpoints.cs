using OrderSphere.Api.Auth;
using OrderSphere.Application.Common.Security;

namespace OrderSphere.Api.Endpoints;

public static class AuthEndpoints
{
    public static RouteGroupBuilder MapAuthEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/auth")
            .WithTags("Authentication");

        // 1. Exchange email/password for a signed JWT Bearer token
        group.MapPost("/login", (LoginRequest request, DemoUserStore userStore, IJwtTokenService tokenService) =>
        {
            var user = userStore.ValidateCredentials(request.Email, request.Password);
            if (user is null)
            {
                return Results.Problem(
                    statusCode: StatusCodes.Status401Unauthorized,
                    title: "Auth.InvalidCredentials",
                    detail: "Invalid email or password.");
            }

            var token = tokenService.GenerateToken(user);
            return Results.Ok(token);
        })
        .AllowAnonymous()
        .WithName("Login")
        .WithSummary("Authenticates a user and returns a signed JWT Bearer token");

        // 2. Inspect currently authenticated user's JWT claims
        group.MapGet("/me", (ICurrentUser currentUser) =>
        {
            return Results.Ok(new
            {
                customerId = currentUser.CustomerId,
                email = currentUser.Email,
                role = currentUser.IsAdmin ? "Admin" : "Customer"
            });
        })
        .RequireAuthorization()
        .WithName("GetCurrentUser")
        .WithSummary("Returns the authenticated user's claims extracted from the JWT");

        return group;
    }
}

public sealed record LoginRequest(string Email, string Password);
