using BuildingBlocks.Infrastructure.Persistence.Outbox;
using Microsoft.EntityFrameworkCore;
using Ordering.Domain.Orders;

namespace Ordering.Api.Infrastructure.Persistence;

public sealed class OrderingDbContext(DbContextOptions<OrderingDbContext> options) : DbContext(options)
{
    public DbSet<Order> Orders => Set<Order>();

    // Eşleme kuralları Configurations/ klasöründe; domain sınıflarında EF'e ait hiçbir şey yok.
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(OrderingDbContext).Assembly);
        // BuildingBlocks'taki eşleme bu assembly'de değil; ayrıca eklenir (ADR-0013).
        modelBuilder.ApplyConfiguration(new OutboxMessageConfiguration());
    }
}
