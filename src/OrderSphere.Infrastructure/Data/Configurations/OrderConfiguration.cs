using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrderSphere.Domain.Orders;
using OrderSphere.Domain.Shared;

namespace OrderSphere.Infrastructure.Data.Configurations;

/// <summary>
/// EF Core Fluent API configuration for the Order Aggregate Root.
/// Maps domain value objects and backing fields cleanly to SQL columns.
/// </summary>
public sealed class OrderConfiguration : IEntityTypeConfiguration<Order>
{
    public void Configure(EntityTypeBuilder<Order> builder)
    {
        builder.ToTable("Orders");

        // Primary Key mapped via Value Converter (OrderId -> Guid)
        builder.HasKey(o => o.Id);
        builder.Property(o => o.Id)
            .HasConversion(id => id.Value, value => new OrderId(value));

        // CustomerId strongly-typed ID conversion
        builder.Property(o => o.CustomerId)
            .HasConversion(id => id.Value, value => new CustomerId(value))
            .IsRequired();

        // Status enum stored as string for database readability
        builder.Property(o => o.Status)
            .HasConversion<string>()
            .HasMaxLength(20)
            .IsRequired();

        builder.Property(o => o.Currency)
            .HasMaxLength(3)
            .IsRequired();

        builder.Property(o => o.CreatedAtUtc)
            .IsRequired();

        builder.Property(o => o.UpdatedAtUtc);

        builder.Property(o => o.CancellationReason)
            .HasMaxLength(500);

        // Ignore computed property that is calculated on the aggregate
        builder.Ignore(o => o.TotalPrice);

        // One-to-many relationship with OrderItem child entities
        builder.HasMany(o => o.Items)
            .WithOne()
            .HasForeignKey(i => i.OrderId)
            .OnDelete(DeleteBehavior.Cascade);

        // Instruct EF Core to write directly to the private _items backing field
        builder.Navigation(o => o.Items)
            .UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}
