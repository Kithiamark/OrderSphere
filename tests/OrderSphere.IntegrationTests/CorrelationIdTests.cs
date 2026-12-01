using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Testing;

namespace OrderSphere.IntegrationTests;

public class CorrelationIdTests : IClassFixture<OrderSphereWebApplicationFactory>
{
    private readonly HttpClient _client;

    public CorrelationIdTests(OrderSphereWebApplicationFactory factory)
    {
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task Request_WithoutCorrelationHeader_GeneratesAndReturnsCorrelationId()
    {
        // Act: Make a request without passing X-Correlation-ID
        var response = await _client.GetAsync("/api/v1/orders/00000000-0000-0000-0000-000000000000");

        // Assert: Response header contains a generated correlation ID
        response.Headers.Contains("X-Correlation-ID").Should().BeTrue();
        var correlationId = response.Headers.GetValues("X-Correlation-ID").FirstOrDefault();
        correlationId.Should().NotBeNullOrWhiteSpace();
    }

    [Fact]
    public async Task Request_WithCustomCorrelationHeader_PropagatesCorrelationIdBack()
    {
        // Arrange
        const string customCorrelationId = "custom-trace-abc-123";
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/v1/orders/00000000-0000-0000-0000-000000000000");
        request.Headers.Add("X-Correlation-ID", customCorrelationId);

        // Act
        var response = await _client.SendAsync(request);

        // Assert: Middleware preserves the client's CorrelationId across the call
        response.Headers.Contains("X-Correlation-ID").Should().BeTrue();
        var returnedId = response.Headers.GetValues("X-Correlation-ID").FirstOrDefault();
        returnedId.Should().Be(customCorrelationId);
    }
}
