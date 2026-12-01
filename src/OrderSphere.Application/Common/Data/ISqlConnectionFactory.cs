using System.Data.Common;

namespace OrderSphere.Application.Common.Data;

/// <summary>
/// Factory that dispenses pooled database connections.
/// Allows queries to execute raw SQL / Stored Procedures directly against ADO.NET
/// without the overhead of EF Core change tracking.
/// </summary>
public interface ISqlConnectionFactory
{
    DbConnection CreateConnection();
}
