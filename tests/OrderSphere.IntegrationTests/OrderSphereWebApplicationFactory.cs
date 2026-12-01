using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;

namespace OrderSphere.IntegrationTests;

/// <summary>
/// Isolated WebApplicationFactory that gives each integration test class its own
/// dedicated temporary SQLite database and backup folder.
/// Uses UseSetting() so the override is present before Program.cs executes.
/// Prevents parallel xUnit test classes from colliding on a shared ordersphere.db file.
/// </summary>
public sealed class OrderSphereWebApplicationFactory : WebApplicationFactory<Program>
{
    private readonly string _tempDir = Path.Combine(
        Path.GetTempPath(),
        $"ordersphere_inttests_{Guid.NewGuid():N}");

    public string BackupDirectory => Path.Combine(_tempDir, "backups");
    private string DatabasePath => Path.Combine(_tempDir, "ordersphere.db");

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        Directory.CreateDirectory(_tempDir);
        Directory.CreateDirectory(BackupDirectory);

        builder.UseSetting("ConnectionStrings:Database", $"Data Source={DatabasePath};Pooling=true;");
        builder.UseSetting("Backup:Directory", BackupDirectory);
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);

        if (disposing)
        {
            try
            {
                SqliteConnection.ClearAllPools();
                if (Directory.Exists(_tempDir))
                {
                    Directory.Delete(_tempDir, recursive: true);
                }
            }
            catch
            {
                // Best-effort cleanup of temp test artifacts
            }
        }
    }
}
