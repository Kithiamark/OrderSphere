using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using OrderSphere.Application.Common.Data;

namespace OrderSphere.Infrastructure.Data;

/// <summary>
/// Implements enterprise-grade online zero-downtime backup & restoration for SQLite.
/// Uses the SQLite Online Backup API (BackupDatabase) to capture a consistent point-in-time snapshot
/// even while read and write queries are executing concurrently.
/// </summary>
public sealed class SqliteDatabaseBackupService : IDatabaseBackupService
{
    private readonly string _connectionString;
    private readonly ILogger<SqliteDatabaseBackupService> _logger;

    public SqliteDatabaseBackupService(IConfiguration configuration, ILogger<SqliteDatabaseBackupService> logger)
    {
        _connectionString = configuration.GetConnectionString("Database")
            ?? "Data Source=ordersphere.db;Pooling=true;";
        _logger = logger;
    }

    public async Task<string> CreateBackupAsync(string destinationDirectory, CancellationToken cancellationToken = default)
    {
        Directory.CreateDirectory(destinationDirectory);

        string timestamp = DateTime.UtcNow.ToString("yyyyMMdd_HHmmss");
        string backupFilePath = Path.Combine(destinationDirectory, $"ordersphere_backup_{timestamp}.db");

        _logger.LogInformation("Starting online database backup to {Path}", backupFilePath);

        // 1. Open source connection (uses pool)
        await using var sourceConnection = new SqliteConnection(_connectionString);
        await sourceConnection.OpenAsync(cancellationToken);

        // 2. Open destination connection (the new backup file)
        await using var destinationConnection = new SqliteConnection($"Data Source={backupFilePath}");
        await destinationConnection.OpenAsync(cancellationToken);

        // 3. Perform atomic online backup using SQLite's internal backup API
        // This locks page-by-page transactionally without taking the API offline!
        sourceConnection.BackupDatabase(destinationConnection);

        _logger.LogInformation("Backup completed successfully. Saved to {Path}", backupFilePath);

        return backupFilePath;
    }

    public async Task RestoreBackupAsync(string backupFilePath, CancellationToken cancellationToken = default)
    {
        if (!File.Exists(backupFilePath))
        {
            throw new FileNotFoundException("Backup file not found", backupFilePath);
        }

        _logger.LogWarning("Restoring database from backup {Path}. Existing data will be overwritten!", backupFilePath);

        // Clear connection pool so no lingering connections block the database file replacement
        SqliteConnection.ClearAllPools();

        // 1. Source is the backup
        await using var backupConnection = new SqliteConnection($"Data Source={backupFilePath}");
        await backupConnection.OpenAsync(cancellationToken);

        // 2. Destination is the live database
        await using var liveConnection = new SqliteConnection(_connectionString);
        await liveConnection.OpenAsync(cancellationToken);

        // 3. Online restore replaces all pages in the live database with backup data
        backupConnection.BackupDatabase(liveConnection);

        _logger.LogInformation("Database restored successfully from {Path}", backupFilePath);
    }
}
