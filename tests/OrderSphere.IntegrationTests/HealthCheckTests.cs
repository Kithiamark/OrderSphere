using System.Net;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace OrderSphere.IntegrationTests;

public class HealthCheckTests : IClassFixture<OrderSphereWebApplicationFactory>
{
    private readonly OrderSphereWebApplicationFactory _factory;
    private readonly HttpClient _client;

    public HealthCheckTests(OrderSphereWebApplicationFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task HealthEndpoint_WithoutAuthToken_Returns200OkAndHealthy()
    {
        // Act: Docker / Kubernetes orchestrator polls /health anonymously
        var response = await _client.GetAsync("/health");

        // Assert: 200 OK with "Healthy" status
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var content = await response.Content.ReadAsStringAsync();
        content.Should().Be("Healthy");
    }

    [Fact]
    public async Task HealthCheckService_IncludesRealSqliteDatabaseCheck()
    {
        using var scope = _factory.Services.CreateScope();
        var healthCheckService = scope.ServiceProvider.GetRequiredService<HealthCheckService>();

        var report = await healthCheckService.CheckHealthAsync();

        report.Status.Should().Be(HealthStatus.Healthy);
        report.Entries.Should().ContainKey("sqlite_database");
        report.Entries["sqlite_database"].Status.Should().Be(HealthStatus.Healthy);
    }
}
