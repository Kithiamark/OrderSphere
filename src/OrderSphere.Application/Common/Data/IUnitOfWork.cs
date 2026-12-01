namespace OrderSphere.Application.Common.Data;

/// <summary>
/// Unit of Work contract to commit transactional changes across aggregates.
/// Defined in Application so handlers can coordinate persistence without
/// depending on EF Core DbContext directly.
/// </summary>
public interface IUnitOfWork
{
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
