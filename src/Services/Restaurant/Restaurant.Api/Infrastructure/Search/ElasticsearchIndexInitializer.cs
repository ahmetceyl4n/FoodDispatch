using Elastic.Clients.Elasticsearch;

namespace Restaurant.Api.Infrastructure.Search;

// Açılışta "restaurants" index'i yoksa mapping'iyle oluşturur. EF'teki MigrateAsync'in Elasticsearch karşılığı.
// Index zaten varsa dokunmaz: mevcut mapping güncellenmez (alan tipi değişikliği yeni index + reindex ister).
internal static partial class ElasticsearchIndexInitializer
{
    public static async Task EnsureIndexAsync(ElasticsearchClient client, ILogger logger, CancellationToken ct)
    {
        var exists = await client.Indices.ExistsAsync(RestaurantSearchIndex.Name, ct);
        if (exists.Exists)
            return;

        var response = await client.Indices.CreateAsync(RestaurantSearchIndex.CreateRequest(), ct);

        // İki kopya aynı anda açılırsa ikincisi "zaten var" hatası alır; bu durum sorun değil.
        var alreadyExists = response.ElasticsearchServerError?.Error?.Type == "resource_already_exists_exception";
        if (!response.IsValidResponse && !alreadyExists)
            throw new InvalidOperationException($"Elasticsearch index'i oluşturulamadı: {response.DebugInformation}");

        LogCreated(logger, RestaurantSearchIndex.Name);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Elasticsearch index'i oluşturuldu: {Index}")]
    private static partial void LogCreated(ILogger logger, string index);
}
