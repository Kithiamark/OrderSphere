using System.Security.Claims;
using Microsoft.IdentityModel.JsonWebTokens;
using OrderSphere.Application.Common.Security;

namespace OrderSphere.Api.Auth;

/// <summary>
/// Reads the authenticated caller's identity from ASP.NET Core's HttpContext.User JWT claims.
/// Bridges the Web layer to the Application layer's ICurrentUser abstraction.
/// </summary>
public sealed class HttpContextCurrentUser : ICurrentUser
{
    private readonly IHttpContextAccessor _httpContextAccessor;

    public HttpContextCurrentUser(IHttpContextAccessor httpContextAccessor)
    {
        _httpContextAccessor = httpContextAccessor;
    }

    private ClaimsPrincipal? User => _httpContextAccessor.HttpContext?.User;

    public bool IsAuthenticated => User?.Identity?.IsAuthenticated == true;

    public bool IsAdmin => IsAuthenticated && User!.IsInRole("Admin");

    public string? Email =>
        User?.FindFirstValue(JwtRegisteredClaimNames.Email)
        ?? User?.FindFirstValue(ClaimTypes.Email);

    public Guid? CustomerId
    {
        get
        {
            var raw = User?.FindFirstValue(JwtRegisteredClaimNames.Sub)
                      ?? User?.FindFirstValue(ClaimTypes.NameIdentifier);

            return Guid.TryParse(raw, out var id) ? id : null;
        }
    }
}
