using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Testing;
using OrderSphere.Api.Auth;
using OrderSphere.Application.Orders.DTOs;

namespace OrderSphere.IntegrationTests;

public class OrdersApiTests : IClassFixture<OrderSphereWebApplicationFactory>
{
    private readonly OrderSphereWebApplicationFactory _factory;

    public OrdersApiTests(OrderSphereWebApplicationFactory factory)
    {
        _factory = factory;
    }

    private async Task<HttpClient> CreateAuthenticatedClientAsync(string email, string password)
    {
        var client = _factory.CreateClient();
        var loginResponse = await client.PostAsJsonAsync("/api/v1/auth/login", new { email, password });
        loginResponse.EnsureSuccessStatusCode();

        var tokenPayload = await loginResponse.Content.ReadFromJsonAsync<JsonElement>();
        var accessToken = tokenPayload.GetProperty("accessToken").GetString();

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        return client;
    }

    [Fact]
    public async Task CreateOrder_WithValidPayload_Returns201Created_AndCanBeRetrieved()
    {
        // 1. ARRANGE: Authenticate as Alice (Customer)
        using var client = await CreateAuthenticatedClientAsync("alice@ordersphere.dev", "AlicePass123!");
        var payload = new
        {
            currency = "USD"
        };

        // 2. ACT: Send real HTTP POST request
        var createResponse = await client.PostAsJsonAsync("/api/v1/orders", payload);

        // 3. ASSERT: Response is HTTP 201 Created
        createResponse.StatusCode.Should().Be(HttpStatusCode.Created);

        var json = await createResponse.Content.ReadFromJsonAsync<JsonElement>();
        var orderId = json.GetProperty("orderId").GetGuid();
        orderId.Should().NotBeEmpty();

        // 4. ACT: Send real HTTP GET request to verify persistence
        var getResponse = await client.GetFromJsonAsync<OrderResponse>($"/api/v1/orders/{orderId}");

        // 5. ASSERT: Retrieved order matches Alice's JWT CustomerId
        getResponse.Should().NotBeNull();
        getResponse!.Id.Should().Be(orderId);
        getResponse.CustomerId.Should().Be(DemoUserStore.AliceCustomerId);
        getResponse.Status.Should().Be("Draft");
        getResponse.Currency.Should().Be("USD");
        getResponse.TotalPrice.Should().Be(0m);
    }

    [Fact]
    public async Task CancelOrder_WhenOrderExists_Returns200Ok_AndTransitionsToCancelled()
    {
        // 1. ARRANGE: Authenticate as Alice and create an order first
        using var client = await CreateAuthenticatedClientAsync("alice@ordersphere.dev", "AlicePass123!");
        var createResponse = await client.PostAsJsonAsync("/api/v1/orders", new { currency = "USD" });
        var json = await createResponse.Content.ReadFromJsonAsync<JsonElement>();
        var orderId = json.GetProperty("orderId").GetGuid();

        var cancelPayload = new
        {
            reason = "Customer ordered wrong item"
        };

        // 2. ACT: Send HTTP POST to cancel endpoint
        var cancelResponse = await client.PostAsJsonAsync($"/api/v1/orders/{orderId}/cancel", cancelPayload);

        // 3. ASSERT
        cancelResponse.StatusCode.Should().Be(HttpStatusCode.OK);

        // Verify status in database via GET
        var getResponse = await client.GetFromJsonAsync<OrderResponse>($"/api/v1/orders/{orderId}");
        getResponse.Should().NotBeNull();
        getResponse!.Status.Should().Be("Cancelled");
        getResponse.CancellationReason.Should().Be("Customer ordered wrong item");
    }

    [Fact]
    public async Task CreateOrder_WithInvalidCurrency_Returns400BadRequest()
    {
        // 1. ARRANGE: Currency with length > 3 (breaks validation rule)
        using var client = await CreateAuthenticatedClientAsync("alice@ordersphere.dev", "AlicePass123!");
        var invalidPayload = new
        {
            currency = "INVALID"
        };

        // 2. ACT
        var response = await client.PostAsJsonAsync("/api/v1/orders", invalidPayload);

        // 3. ASSERT: ValidationBehavior intercepted and rejected before hitting handler
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task GetOrderSummary_WhenOrderExists_ReturnsSummaryViaPooledSqlConnection()
    {
        // 1. ARRANGE: Authenticate as Alice and create an order first
        using var client = await CreateAuthenticatedClientAsync("alice@ordersphere.dev", "AlicePass123!");
        var createResponse = await client.PostAsJsonAsync("/api/v1/orders", new { currency = "EUR" });
        var json = await createResponse.Content.ReadFromJsonAsync<JsonElement>();
        var orderId = json.GetProperty("orderId").GetGuid();

        // 2. ACT: Query the raw SQL / connection pool endpoint
        var summaryResponse = await client.GetAsync($"/api/v1/orders/{orderId}/summary");

        // 3. ASSERT
        summaryResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var summary = await summaryResponse.Content.ReadFromJsonAsync<OrderSummaryDto>();

        summary.Should().NotBeNull();
        summary!.OrderId.Should().Be(orderId);
        summary.CustomerId.Should().Be(DemoUserStore.AliceCustomerId);
        summary.Status.Should().Be("Draft");
        summary.Currency.Should().Be("EUR");
        summary.TotalPrice.Should().Be(0m);
        summary.ItemCount.Should().Be(0);
    }
}
