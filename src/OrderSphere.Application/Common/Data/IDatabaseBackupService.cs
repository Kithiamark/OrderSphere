namespace OrderSphere.Application.Common.Data;

/// <summary>
/// Contract for database disaster recovery operations.
/// </summary>
public interface IDatabaseBackupService
{
    Task<string> CreateBackupAsync(string destinationDirectory, CancellationToken cancellationToken = default);
    Task RestoreBackupAsync(string backupFilePath, CancellationToken cancellationToken = default);
}
