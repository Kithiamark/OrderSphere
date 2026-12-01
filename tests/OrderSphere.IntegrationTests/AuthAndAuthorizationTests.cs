using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Testing;
using OrderSphere.Api.Auth;

namespace OrderSphere.IntegrationTests;

public class AuthAndAuthorizationTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;

    public AuthAndAuthorizationTests(WebApplicationFactory<Program> factory)
    {
        _factory = factory;
    }

    private async Task<HttpClient> LoginAsAsync(string email, string password)
    {
        var client = _factory.CreateClient();
        var response = await client.PostAsJsonAsync("/api/v1/auth/login", new { email, password });
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        var token = body.GetProperty("accessToken").GetString();
        token.Should().NotBeNullOrWhiteSpace();

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    [Fact]
    public async Task ProtectedOrdersEndpoint_WithoutToken_Returns401Unauthorized()
    {
        using var client = _factory.CreateClient();

        var response = await client.PostAsJsonAsync("/api/v1/orders", new { currency = "USD" });

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task ProtectedOrdersEndpoint_WithTamperedToken_Returns401Unauthorized()
    {
        using var aliceClient = await LoginAsAsync("alice@ordersphere.dev", "AlicePass123!");
        var validToken = aliceClient.DefaultRequestHeaders.Authorization!.Parameter!;

        // Flip a character in the signature section to simulate tampering
        var tamperedToken = validToken[..^1] + (validToken[^1] == 'A' ? 'B' : 'A');

        using var attackerClient = _factory.CreateClient();
        attackerClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", tamperedToken);

        var response = await attackerClient.GetAsync("/api/v1/auth/me");

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Login_WithWrongPassword_Returns401Unauthorized()
    {
        using var client = _factory.CreateClient();

        var response = await client.PostAsJsonAsync("/api/v1/auth/login", new
        {
            email = "alice@ordersphere.dev",
            password = "WrongPassword!"
        });

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task GetMe_WithValidToken_ReturnsDecodedJwtClaims()
    {
        using var aliceClient = await LoginAsAsync("alice@ordersphere.dev", "AlicePass123!");

        var response = await aliceClient.GetAsync("/api/v1/auth/me");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var claims = await response.Content.ReadFromJsonAsync<JsonElement>();
        claims.GetProperty("customerId").GetGuid().Should().Be(DemoUserStore.AliceCustomerId);
        claims.GetProperty("email").GetString().Should().Be("alice@ordersphere.dev");
        claims.GetProperty("role").GetString().Should().Be("Customer");
    }

    [Fact]
    public async Task OrderOwnership_BobCannotViewSummaryOrCancelAlicesOrder_Returns403Forbidden()
    {
        // 1. Alice creates an order
        using var aliceClient = await LoginAsAsync("alice@ordersphere.dev", "AlicePass123!");
        var createResp = await aliceClient.PostAsJsonAsync("/api/v1/orders", new { currency = "USD" });
        createResp.StatusCode.Should().Be(HttpStatusCode.Created);
        var orderId = (await createResp.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("orderId").GetGuid();

        // 2. Bob logs in with his own valid JWT and tries to access Alice's order (IDOR attack)
        using var bobClient = await LoginAsAsync("bob@ordersphere.dev", "BobPass123!");

        var getResp = await bobClient.GetAsync($"/api/v1/orders/{orderId}");
        var summaryResp = await bobClient.GetAsync($"/api/v1/orders/{orderId}/summary");
        var cancelResp = await bobClient.PostAsJsonAsync($"/api/v1/orders/{orderId}/cancel", new { reason = "Bob trying to cancel" });

        // 3. All three endpoints reject Bob with 403 Forbidden
        getResp.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        summaryResp.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        cancelResp.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task OrderOwnership_AdminCanViewAndCancelAlicesOrder_Returns200Ok()
    {
        // 1. Alice creates an order
        using var aliceClient = await LoginAsAsync("alice@ordersphere.dev", "AlicePass123!");
        var createResp = await aliceClient.PostAsJsonAsync("/api/v1/orders", new { currency = "USD" });
        var orderId = (await createResp.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("orderId").GetGuid();

        // 2. Admin logs in and views + cancels Alice's order
        using var adminClient = await LoginAsAsync("admin@ordersphere.dev", "AdminPass123!");

        var getResp = await adminClient.GetAsync($"/api/v1/orders/{orderId}");
        var cancelResp = await adminClient.PostAsJsonAsync($"/api/v1/orders/{orderId}/cancel", new { reason = "Cancelled by support admin" });

        getResp.StatusCode.Should().Be(HttpStatusCode.OK);
        cancelResp.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task AdminBackupEndpoint_EnforcesRequireAdminRolePolicy()
    {
        // 1. Customer (Alice) gets 403 Forbidden
        using var aliceClient = await LoginAsAsync("alice@ordersphere.dev", "AlicePass123!");
        var aliceResp = await aliceClient.PostAsync("/api/v1/admin/backups", null);
        aliceResp.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        // 2. Admin gets 200 OK and creates a backup snapshot
        using var adminClient = await LoginAsAsync("admin@ordersphere.dev", "AdminPass123!");
        var adminResp = await adminClient.PostAsync("/api/v1/admin/backups", null);
        adminResp.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await adminResp.Content.ReadFromJsonAsync<JsonElement>();
        var backupFile = body.GetProperty("backupFile").GetString();
        backupFile.Should().NotBeNullOrWhiteSpace();

        // Cleanup generated test backup file
        var fullPath = Path.Combine(AppContext.BaseDirectory, "backups", backupFile!);
        if (File.Exists(fullPath))
        {
            File.Delete(fullPath);
        }
    }
}
