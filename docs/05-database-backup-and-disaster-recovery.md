# 05. Database Backup & Disaster Recovery

> **The Donkey & Soup Analogy**:
> Imagine you run a bank with a physical paper transaction ledger.
> While the bank teller is writing:
> `Line 42: Transfer $50,000 from Alice to Bob`
> Someone runs in with a photocopier, photocopies the page while the teller's pen is halfway across the paper, and runs out.
> The photocopy has Alice's account deducted, but Bob's account credited is missing because the pen hadn't reached that box yet!
> 
> Later, the bank burns down. You pull out the photocopy. Alice lost $50,000 and Bob never got it. The numbers don't balance.
> **That is what happens if you run `cp database.db backup.db` while a database is actively running!**

---

## 1. Why Naive File Copying Corrupts Live Databases

Beginners often think: *"I use SQLite (or PostgreSQL). It's just a file on disk! I'll just write a cron job that runs `cp data.db backup.db` every night."*

### The Disaster: Write-Ahead Logging (WAL)
Modern relational database engines do not write changes directly into the main `.db` file immediately. That would be too slow!
Instead, they use **Write-Ahead Logging (WAL)**:
1. Writes are appended to a temporary fast journal file (e.g., `ordersphere.db-wal` or PostgreSQL WAL segments) in RAM and disk.
2. Periodically, a background thread checkpoints those journal pages and merges them into the main database file.
3. If you copy the main file while a write is occurring:
   - Part of the file contains new transaction pages; another part contains old pages.
   - The file header's transaction counter doesn't match the data pages.
   - **Result:** When you try to restore the file, the engine throws: `Database disk image is malformed` or `Corrupt block header`. Your data is permanently gone.

---

## 2. The Solution: Zero-Downtime Online Backup API

To create a 100% consistent backup without taking the website offline, we must ask the database engine itself to create the backup using its internal transaction locks.

| Database Engine | Enterprise Backup Command |
| :--- | :--- |
| **PostgreSQL** | `pg_dump -Fc -U ordersphere -h localhost orderspheredb > backup.dump` |
| **SQL Server** | `BACKUP DATABASE OrderSphere TO DISK = 'C:\backups\order.bak' WITH CHECKSUM` |
| **SQLite** | The `BackupDatabase()` Online API in C# |

---

## 3. How We Implemented Online Backup in C# (Step-by-Step)

Look at [SqliteDatabaseBackupService.cs](file:///home/kithia/Documents/antigravity/goofy-bardeen/src/OrderSphere.Infrastructure/Data/SqliteDatabaseBackupService.cs):

### Step 1: The Contract in the Application Layer
Look at [IDatabaseBackupService.cs](file:///home/kithia/Documents/antigravity/goofy-bardeen/src/OrderSphere.Application/Common/Data/IDatabaseBackupService.cs):
```csharp
public interface IDatabaseBackupService
{
    Task<string> CreateBackupAsync(string destinationDirectory, CancellationToken cancellationToken = default);
    Task RestoreBackupAsync(string backupFilePath, CancellationToken cancellationToken = default);
}
```

### Step 2: The Implementation in Infrastructure Layer
```csharp
public async Task<string> CreateBackupAsync(string destinationDirectory, CancellationToken cancellationToken)
{
    Directory.CreateDirectory(destinationDirectory);

    string timestamp = DateTime.UtcNow.ToString("yyyyMMdd_HHmmss");
    string backupFilePath = Path.Combine(destinationDirectory, $"ordersphere_backup_{timestamp}.db");

    _logger.LogInformation("Starting online database backup to {Path}", backupFilePath);

    // 1. Open source connection to the live database (uses connection pool)
    await using var sourceConnection = new SqliteConnection(_connectionString);
    await sourceConnection.OpenAsync(cancellationToken);

    // 2. Open destination connection to the new backup file
    await using var destinationConnection = new SqliteConnection($"Data Source={backupFilePath}");
    await destinationConnection.OpenAsync(cancellationToken);

    // 3. ATOMIC ONLINE BACKUP
    // Locks one memory page at a time, copies it, and releases the lock.
    // The live API keeps taking customer orders without dropping a single request!
    sourceConnection.BackupDatabase(destinationConnection);

    _logger.LogInformation("Backup completed successfully. Saved to {Path}", backupFilePath);

    return backupFilePath;
}
```

---

## 4. Disaster Recovery: Restoring from a Backup in C#

What happens when an engineer accidentally drops a table or ransomware attacks?
You execute **Disaster Recovery**:

```csharp
public async Task RestoreBackupAsync(string backupFilePath, CancellationToken cancellationToken)
{
    if (!File.Exists(backupFilePath))
        throw new FileNotFoundException("Backup file not found", backupFilePath);

    _logger.LogWarning("Restoring database from backup {Path}. Existing data will be overwritten!", backupFilePath);

    // 1. IMPORTANT: Clear the ADO.NET connection pool!
    // If other threads hold open connection handles to the live DB file, the restore will fail with file lock errors.
    SqliteConnection.ClearAllPools();

    // 2. Open connection to the backup file (Source)
    await using var backupConnection = new SqliteConnection($"Data Source={backupFilePath}");
    await backupConnection.OpenAsync(cancellationToken);

    // 3. Open connection to the live database (Destination)
    await using var liveConnection = new SqliteConnection(_connectionString);
    await liveConnection.OpenAsync(cancellationToken);

    // 4. Overwrite live database pages with the pristine backup snapshot
    backupConnection.BackupDatabase(liveConnection);

    _logger.LogInformation("Database restored successfully from {Path}", backupFilePath);
}
```

---

## 5. How We Automated Verification of the Disaster Recovery Drill

A backup that has never been tested in a restoration drill is not a backup; it's a prayer.

Look at how we wrote an automated test in [DatabaseBackupRestoreTests.cs](file:///home/kithia/Documents/antigravity/goofy-bardeen/tests/OrderSphere.IntegrationTests/DatabaseBackupRestoreTests.cs):
```csharp
[Fact]
public async Task CreateBackupAndRestore_ShouldPreserveDataIntegrity()
{
    // 1. ARRANGE: Create Order #1 in the database
    var order1 = Order.Create(new CustomerId(Guid.NewGuid()), "USD").Value;
    await repo.AddAsync(order1);
    await uow.SaveChangesAsync();

    // 2. ACT (Backup): Take a Point-in-Time Snapshot
    string backupPath = await backupService.CreateBackupAsync(tempDir);

    // 3. MUTATE: Add Order #2 AFTER the snapshot was taken
    var order2 = Order.Create(new CustomerId(Guid.NewGuid()), "USD").Value;
    await repo.AddAsync(order2);
    await uow.SaveChangesAsync();

    // 4. ACT (Restore Drill): Revert to the snapshot!
    await backupService.RestoreBackupAsync(backupPath);

    // 5. ASSERT:
    // Order #1 STILL EXISTS with complete line items!
    var retrieved1 = await repo.GetByIdAsync(order1.Id);
    retrieved1.Should().NotBeNull();

    // Order #2 DOES NOT EXIST (successfully rolled back to the exact point in time)
    var retrieved2 = await repo.GetByIdAsync(order2.Id);
    retrieved2.Should().BeNull();
}
```
You can also run our automated bash drill anytime:
```bash
./scripts/db/backup_restore_demo.sh
```
