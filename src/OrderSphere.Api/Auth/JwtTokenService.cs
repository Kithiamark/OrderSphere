using System.Security.Claims;
using System.Text;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace OrderSphere.Api.Auth;

public interface IJwtTokenService
{
    TokenResult GenerateToken(DemoUser user);
}

public sealed record TokenResult(
    string AccessToken,
    string TokenType,
    int ExpiresInSeconds,
    Guid CustomerId,
    string Email,
    string Role);

/// <summary>
/// Issues cryptographically signed HS256 JSON Web Tokens using Microsoft's modern JsonWebTokenHandler.
/// </summary>
public sealed class JwtTokenService : IJwtTokenService
{
    private readonly JwtOptions _options;
    private readonly JsonWebTokenHandler _tokenHandler = new();

    public JwtTokenService(IOptions<JwtOptions> options)
    {
        _options = options.Value;
    }

    public TokenResult GenerateToken(DemoUser user)
    {
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_options.SecretKey));
        var credentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        var nowUtc = DateTime.UtcNow;
        var expiresUtc = nowUtc.AddMinutes(_options.ExpirationMinutes);

        var claims = new[]
        {
            new Claim(JwtRegisteredClaimNames.Sub, user.CustomerId.ToString()),
            new Claim(JwtRegisteredClaimNames.Email, user.Email),
            new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
            new Claim("role", user.Role)
        };

        var descriptor = new SecurityTokenDescriptor
        {
            Issuer = _options.Issuer,
            Audience = _options.Audience,
            Subject = new ClaimsIdentity(claims),
            NotBefore = nowUtc,
            IssuedAt = nowUtc,
            Expires = expiresUtc,
            SigningCredentials = credentials
        };

        var token = _tokenHandler.CreateToken(descriptor);

        return new TokenResult(
            AccessToken: token,
            TokenType: "Bearer",
            ExpiresInSeconds: _options.ExpirationMinutes * 60,
            CustomerId: user.CustomerId,
            Email: user.Email,
            Role: user.Role);
    }
}
