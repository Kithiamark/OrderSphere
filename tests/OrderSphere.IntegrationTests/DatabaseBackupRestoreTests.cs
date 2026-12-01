using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using OrderSphere.Application.Common.Data;
using OrderSphere.Domain.Orders;
using OrderSphere.Domain.Shared;

namespace OrderSphere.IntegrationTests;

public class DatabaseBackupRestoreTests : IClassFixture<OrderSphereWebApplicationFactory>
{
    private readonly OrderSphereWebApplicationFactory _factory;
    private readonly IServiceProvider _services;

    public DatabaseBackupRestoreTests(OrderSphereWebApplicationFactory factory)
    {
        _factory = factory;
        _services = factory.Services;
    }

    [Fact]
    public async Task CreateBackupAndRestore_ShouldPreserveDataIntegrity()
    {
        // 1. ARRANGE: Create an order in the database
        using (var scope = _services.CreateScope())
        {
            var repo = scope.ServiceProvider.GetRequiredService<IOrderRepository>();
            var uow = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

            var order = Order.Create(new CustomerId(Guid.NewGuid()), "USD").Value;
            var sku = Sku.Create("PROD-TEST-1").Value;
            var price = Money.Create(50.00m, "USD").Value;
            order.AddItem(sku, price, 2);

            await repo.AddAsync(order);
            await uow.SaveChangesAsync();
        }

        // 2. ACT (Backup): Trigger online point-in-time backup
        string backupFilePath;
        var backupDir = _factory.BackupDirectory;

        using (var scope = _services.CreateScope())
        {
            var backupService = scope.ServiceProvider.GetRequiredService<IDatabaseBackupService>();
            backupFilePath = await backupService.CreateBackupAsync(backupDir);
        }

        File.Exists(backupFilePath).Should().BeTrue();

        // 3. ACT (Mutate): Add another order AFTER the backup was created
        Guid secondOrderId;
        using (var scope = _services.CreateScope())
        {
            var repo = scope.ServiceProvider.GetRequiredService<IOrderRepository>();
            var uow = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

            var secondOrder = Order.Create(new CustomerId(Guid.NewGuid()), "USD").Value;
            secondOrderId = secondOrder.Id.Value;

            await repo.AddAsync(secondOrder);
            await uow.SaveChangesAsync();
        }

        // Verify second order exists before restore
        using (var scope = _services.CreateScope())
        {
            var repo = scope.ServiceProvider.GetRequiredService<IOrderRepository>();
            var retrieved = await repo.GetByIdAsync(new OrderId(secondOrderId));
            retrieved.Should().NotBeNull();
        }

        // 4. ACT (Restore Drill): Roll back to the backup snapshot
        using (var scope = _services.CreateScope())
        {
            var backupService = scope.ServiceProvider.GetRequiredService<IDatabaseBackupService>();
            await backupService.RestoreBackupAsync(backupFilePath);
        }

        // 5. ASSERT: Second order should no longer exist (restored to point-in-time snapshot)
        using (var scope = _services.CreateScope())
        {
            var repo = scope.ServiceProvider.GetRequiredService<IOrderRepository>();
            var retrieved = await repo.GetByIdAsync(new OrderId(secondOrderId));
            retrieved.Should().BeNull();
        }

        // Cleanup
        if (File.Exists(backupFilePath))
        {
            File.Delete(backupFilePath);
        }
    }
}
