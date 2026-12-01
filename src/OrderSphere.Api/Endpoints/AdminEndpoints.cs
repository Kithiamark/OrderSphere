using OrderSphere.Application.Common.Data;

namespace OrderSphere.Api.Endpoints;

public static class AdminEndpoints
{
    public static RouteGroupBuilder MapAdminEndpoints(this IEndpointRouteBuilder app)
    {
        // Entire group requires the "Admin" role policy (Customers receive 403 Forbidden)
        var group = app.MapGroup("/api/v1/admin")
            .WithTags("Admin")
            .RequireAuthorization("RequireAdmin");

        // Trigger a zero-downtime online SQLite backup
        group.MapPost("/backups", async (
            IDatabaseBackupService backupService,
            IConfiguration configuration,
            CancellationToken ct) =>
        {
            var backupDir = configuration["Backup:Directory"]
                ?? Path.Combine(AppContext.BaseDirectory, "backups");

            var backupPath = await backupService.CreateBackupAsync(backupDir, ct);

            return Results.Ok(new
            {
                message = "Online database backup completed successfully.",
                backupFile = Path.GetFileName(backupPath),
                createdAtUtc = DateTime.UtcNow
            });
        })
        .WithName("CreateDatabaseBackup")
        .WithSummary("Creates an atomic online point-in-time database backup (Admin only)");

        return group;
    }
}
