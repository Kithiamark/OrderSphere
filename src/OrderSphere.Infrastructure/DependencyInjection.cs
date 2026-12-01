using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OrderSphere.Application.Common.Data;
using OrderSphere.Domain.Orders;
using OrderSphere.Infrastructure.Data;
using OrderSphere.Infrastructure.Data.Repositories;

namespace OrderSphere.Infrastructure;

public static class DependencyInjection
{
    /// <summary>
    /// Registers Infrastructure services: EF Core DbContext, Repositories, UnitOfWork,
    /// ISqlConnectionFactory (pooling), and IDatabaseBackupService (disaster recovery).
    /// </summary>
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddDbContext<ApplicationDbContext>((sp, options) =>
        {
            var config = sp.GetRequiredService<IConfiguration>();
            var dbConnectionString = config.GetConnectionString("Database")
                ?? "Data Source=ordersphere.db;Pooling=true;";
            options.UseSqlite(dbConnectionString);
        });

        services.AddScoped<IOrderRepository, OrderRepository>();
        services.AddScoped<IUnitOfWork>(sp => sp.GetRequiredService<ApplicationDbContext>());

        // Register the connection factory as a Singleton since connection pooling is process-wide
        services.AddSingleton<ISqlConnectionFactory, SqliteConnectionFactory>();

        // Register the database backup and disaster recovery service
        services.AddTransient<IDatabaseBackupService, SqliteDatabaseBackupService>();

        return services;
    }
}
