using Microsoft.EntityFrameworkCore;

namespace Ordering.Api.Infrastructure.Persistence;

// Şimdilik boş: Order aggregate'i, OrderSaga ve outbox tabloları sonraki adımlarda eklenecek.
public sealed class OrderingDbContext(DbContextOptions<OrderingDbContext> options) : DbContext(options)
{
    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(OrderingDbContext).Assembly);
}
