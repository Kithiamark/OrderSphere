namespace OrderSphere.Api.Auth;

/// <summary>
/// Strongly-typed configuration for JWT issuance and validation (.NET Options Pattern).
/// Bound from the "Jwt" section in appsettings.json or environment variables (Jwt__SecretKey, etc.).
/// </summary>
public sealed class JwtOptions
{
    public const string SectionName = "Jwt";

    public string Issuer { get; init; } = string.Empty;
    public string Audience { get; init; } = string.Empty;
    public string SecretKey { get; init; } = string.Empty;
    public int ExpirationMinutes { get; init; } = 60;
}
