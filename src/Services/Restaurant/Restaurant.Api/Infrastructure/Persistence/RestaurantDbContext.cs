using Microsoft.EntityFrameworkCore;
using BuildingBlocks.Infrastructure.Persistence.Outbox;
using RestaurantAggregate = Restaurant.Domain.Restaurants.Restaurant;

namespace Restaurant.Api.Infrastructure.Persistence;

public sealed class RestaurantDbContext(DbContextOptions<RestaurantDbContext> options) : DbContext(options)
{
    public DbSet<RestaurantAggregate> Restaurants => Set<RestaurantAggregate>();

    // Eşleme kuralları Configurations/ klasöründe; domain sınıflarında EF'e ait hiçbir şey yok.
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(RestaurantDbContext).Assembly);
        // BuildingBlocks'taki eşleme bu assembly'de değil; ayrıca eklenir (ADR-0013).
        modelBuilder.ApplyConfiguration(new OutboxMessageConfiguration());
    }
}
