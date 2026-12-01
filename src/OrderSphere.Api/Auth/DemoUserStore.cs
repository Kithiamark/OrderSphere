using System.Security.Cryptography;
using System.Text;

namespace OrderSphere.Api.Auth;

public sealed record DemoUser(
    Guid CustomerId,
    string Email,
    string Role,
    byte[] PasswordSalt,
    byte[] PasswordHash);

/// <summary>
/// Seeded in-memory user store for authentication demos and tests.
/// Demonstrates proper PBKDF2-SHA256 salted password hashing and constant-time comparison
/// (never store or compare plaintext passwords!).
/// In production, swap this behind an interface for ASP.NET Core Identity, Auth0, or Keycloak.
/// </summary>
public sealed class DemoUserStore
{
    private const int Iterations = 100_000;
    private const int HashSizeBytes = 32;

    public static readonly Guid AliceCustomerId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    public static readonly Guid BobCustomerId = Guid.Parse("22222222-2222-2222-2222-222222222222");
    public static readonly Guid AdminUserId = Guid.Parse("99999999-9999-9999-9999-999999999999");

    private readonly Dictionary<string, DemoUser> _users;

    public DemoUserStore()
    {
        var users = new[]
        {
            CreateUser(AliceCustomerId, "alice@ordersphere.dev", "AlicePass123!", "Customer"),
            CreateUser(BobCustomerId, "bob@ordersphere.dev", "BobPass123!", "Customer"),
            CreateUser(AdminUserId, "admin@ordersphere.dev", "AdminPass123!", "Admin")
        };

        _users = users.ToDictionary(u => u.Email, StringComparer.OrdinalIgnoreCase);
    }

    public DemoUser? ValidateCredentials(string email, string password)
    {
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
        {
            return null;
        }

        if (!_users.TryGetValue(email.Trim(), out var user))
        {
            return null;
        }

        var computedHash = HashPassword(password, user.PasswordSalt);

        // Constant-time comparison prevents timing side-channel attacks
        return CryptographicOperations.FixedTimeEquals(computedHash, user.PasswordHash)
            ? user
            : null;
    }

    private static DemoUser CreateUser(Guid customerId, string email, string plainPassword, string role)
    {
        var salt = RandomNumberGenerator.GetBytes(16);
        var hash = HashPassword(plainPassword, salt);
        return new DemoUser(customerId, email, role, salt, hash);
    }

    private static byte[] HashPassword(string password, byte[] salt)
    {
        return Rfc2898DeriveBytes.Pbkdf2(
            Encoding.UTF8.GetBytes(password),
            salt,
            Iterations,
            HashAlgorithmName.SHA256,
            HashSizeBytes);
    }
}
