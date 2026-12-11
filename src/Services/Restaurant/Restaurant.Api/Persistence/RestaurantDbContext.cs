using Microsoft.EntityFrameworkCore;
using RestaurantAggregate = Restaurant.Domain.Restaurants.Restaurant;

namespace Restaurant.Api.Persistence;

public sealed class RestaurantDbContext(DbContextOptions<RestaurantDbContext> options) : DbContext(options)
{
    public DbSet<RestaurantAggregate> Restaurants => Set<RestaurantAggregate>();

    // Eşleme kuralları Configurations/ klasöründe; domain sınıflarında EF'e ait hiçbir şey yok.
    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(RestaurantDbContext).Assembly);
}
