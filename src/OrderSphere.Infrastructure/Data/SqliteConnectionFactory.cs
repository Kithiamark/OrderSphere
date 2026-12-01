using System.Data.Common;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Configuration;
using OrderSphere.Application.Common.Data;

namespace OrderSphere.Infrastructure.Data;

/// <summary>
/// Implements ISqlConnectionFactory using Microsoft.Data.Sqlite.
/// SqliteConnection internally implements connection pooling.
/// </summary>
public sealed class SqliteConnectionFactory : ISqlConnectionFactory
{
    private readonly string _connectionString;

    public SqliteConnectionFactory(IConfiguration configuration)
    {
        _connectionString = configuration.GetConnectionString("Database")
            ?? "Data Source=ordersphere.db;Pooling=true;";
    }

    public DbConnection CreateConnection()
    {
        return new SqliteConnection(_connectionString);
    }
}
