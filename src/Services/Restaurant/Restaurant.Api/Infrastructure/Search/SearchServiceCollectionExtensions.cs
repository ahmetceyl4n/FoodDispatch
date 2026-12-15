using Elastic.Clients.Elasticsearch;

namespace Restaurant.Api.Infrastructure.Search;

internal static class SearchServiceCollectionExtensions
{
    // ElasticsearchClient thread-safe ve içinde bağlantı havuzu tutar; tek örnek (singleton) kullanılır.
    public static IServiceCollection AddRestaurantSearch(this IServiceCollection services, IConfiguration configuration)
    {
        var url = configuration.GetConnectionString("Elasticsearch")
            ?? throw new InvalidOperationException("ConnectionStrings:Elasticsearch tanımlı değil.");

        var settings = new ElasticsearchClientSettings(new Uri(url))
            .DefaultIndex(RestaurantSearchIndex.Alias) // okuma her zaman alias üzerinden
            .RequestTimeout(TimeSpan.FromSeconds(5)); // Varsayılan 60 sn; arama isteği bu kadar beklememeli

        services.AddSingleton(new ElasticsearchClient(settings));
        return services;
    }
}
