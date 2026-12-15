using System.Globalization;
using BuildingBlocks.Infrastructure.Persistence;
using Elastic.Clients.Elasticsearch;
using Elastic.Clients.Elasticsearch.Core.Bulk;
using Elastic.Clients.Elasticsearch.IndexManagement;
using Microsoft.EntityFrameworkCore;
using Restaurant.Api.Infrastructure.Persistence;

namespace Restaurant.Api.Infrastructure.Search;

// Indexer başlarken arama index'ini kodun beklediği hâle getirir (ADR-0013). EF'teki MigrateAsync'in karşılığı.
//  1. Alias zaten CurrentName'i gösteriyorsa: hazır, hiçbir şey yapma.
//  2. CurrentName yoksa mapping'iyle oluştur.
//  3. Postgres'teki tüm restoranları sayfa sayfa okuyup toplu (bulk) yaz, her biri kendi versiyonuyla.
//  4. Alias'ı tek atomik işlemle CurrentName'e çevir, eski index'leri sil.
// Yarıda kesilirse bir sonraki açılışta 2-3-4 tekrar çalışır; zaten yazılmış dokümanlar aynı versiyonla
// geldiği için 409 alır ve sorun çıkmaz (tekrarlanabilir).
internal static partial class ElasticsearchIndexInitializer
{
    private const int PageSize = 500;

    public static async Task EnsureCurrentIndexAsync(
        ElasticsearchClient client, RestaurantDbContext db, ILogger logger, CancellationToken ct)
    {
        var current = RestaurantSearchIndex.CurrentName;

        // 1. Alias doğru index'i gösteriyor mu?
        var aliasReady = await client.Indices.ExistsAliasAsync(
            new ExistsAliasRequest(Indices.Index(current), Names.Parse(RestaurantSearchIndex.Alias, CultureInfo.InvariantCulture)), ct);
        ThrowIfUnavailable(aliasReady);
        if (aliasReady.Exists)
            return;

        LogRebuildStarted(logger, current);

        // 2. Index yoksa oluştur.
        var exists = await client.Indices.ExistsAsync(current, ct);
        ThrowIfUnavailable(exists);
        if (!exists.Exists)
        {
            var created = await client.Indices.CreateAsync(RestaurantSearchIndex.CreateRequest(current), ct);
            // İki kopya aynı anda açılırsa ikincisi "zaten var" hatası alır; sorun değil.
            var alreadyExists = created.ElasticsearchServerError?.Error?.Type == "resource_already_exists_exception";
            if (!created.IsValidResponse && !alreadyExists)
                throw new InvalidOperationException($"Index oluşturulamadı: {created.DebugInformation}");
        }

        // 3. Postgres'ten doldur.
        var total = await FillFromDatabaseAsync(client, db, current, logger, ct);

        // 4. Alias'ı çevir.
        await SwapAliasAsync(client, current, ct);

        LogRebuildFinished(logger, current, total);
    }

    // Tüm restoranları id sırasıyla 500'erli sayfalarla okur ve toplu yazar. Yazılan doküman sayısını döner.
    // Keyset sayfalama (WHERE id > son_id): OFFSET gibi her sayfada baştan saymaz, sayfa sayısı arttıkça yavaşlamaz.
    public static async Task<int> FillFromDatabaseAsync(
        ElasticsearchClient client, RestaurantDbContext db, string indexName, ILogger logger, CancellationToken ct)
    {
        var total = 0;
        Guid? lastId = null;

        while (true)
        {
            // AsNoTracking: sadece okuyoruz; takip edilen root'ları versiyon interceptor'ı görmesin.
            var page = await db.Restaurants
                .AsNoTracking()
                .Where(r => lastId == null || r.Id.CompareTo(lastId.Value) > 0)
                .OrderBy(r => r.Id)
                .Take(PageSize)
                .Select(r => new { Restaurant = r, Version = EF.Property<long>(r, AggregateVersionInterceptor.VersionProperty) })
                .ToListAsync(ct);

            if (page.Count == 0)
                return total;

            // Her restoran kendi versiyonuyla: indexer aynı anda daha yenisini yazdıysa bu eski hâl 409 alır.
            var request = new BulkRequest(indexName)
            {
                Operations = [.. page.Select(p => new BulkIndexOperation<RestaurantSearchDocument>(RestaurantSearchDocument.From(p.Restaurant))
                {
                    Id = p.Restaurant.Id,
                    Version = p.Version,
                    VersionType = VersionType.External,
                })],
            };
            var response = await client.BulkAsync(request, ct);
            ThrowIfUnavailable(response);

            // Bulk isteği bütün olarak başarılı olsa bile tek tek dokümanlar hata almış olabilir.
            foreach (var item in response.Items.Where(i => i.Status is not (>= 200 and < 300) and not 409))
            {
                if (item.Status is 429 or >= 500)
                    throw new ElasticsearchUnavailableException($"Bulk yazma başarısız: {item.Status} {item.Error?.Reason}");
                // Bu dokümana özgü hata (ör. 400): atla, logla. Restoran bir sonraki değişikliğinde tekrar denenir.
                LogDocumentRejected(logger, item.Id ?? "?", item.Status, item.Error?.Reason ?? "");
            }

            total += page.Count;
            lastId = page[^1].Restaurant.Id;
        }
    }

    // Tek bir atomik işlemde: alias'ı eski index'lerden kaldır, yenisine ekle, eski index'leri sil.
    // Atomik olduğu için arada "alias hiçbir şeyi göstermiyor" anı yoktur.
    private static async Task SwapAliasAsync(ElasticsearchClient client, string current, CancellationToken ct)
    {
        var all = await client.Indices.GetAsync(Indices.Parse($"{RestaurantSearchIndex.Alias}*", CultureInfo.InvariantCulture), ct);
        ThrowIfUnavailable(all);
        var oldIndices = all.Indices.Keys.Select(k => k.ToString()).Where(name => name != current).ToList();

        List<IndexUpdateAliasesAction> actions =
        [
            new AddAction { Index = current, Alias = RestaurantSearchIndex.Alias },
        ];
        // Eski index'leri aynı işlemde sil (alias onlardan da düşer). İlk sürümde alias'sız "restaurants" adlı
        // bir index vardı; alias ile aynı adı taşıdığı için o da burada silinmek zorunda.
        actions.AddRange(oldIndices.Select(name => (IndexUpdateAliasesAction)new RemoveIndexAction { Index = name }));

        var response = await client.Indices.UpdateAliasesAsync(new UpdateAliasesRequest { Actions = actions }, ct);
        ThrowIfUnavailable(response);
        if (!response.IsValidResponse)
            throw new InvalidOperationException($"Alias çevrilemedi: {response.DebugInformation}");
    }

    // Cevap hiç gelmediyse ya da sunucu tarafı hatasıysa: sorun sistemde, indexer backoff ile beklesin.
    private static void ThrowIfUnavailable(Elastic.Transport.Products.Elasticsearch.ElasticsearchResponse response)
    {
        var status = response.ApiCallDetails.HttpStatusCode;
        if (status is null or 429 or >= 500)
            throw new ElasticsearchUnavailableException(response.DebugInformation);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Arama index'i hazırlanıyor: {Index} (oluştur → doldur → alias)")]
    private static partial void LogRebuildStarted(ILogger logger, string index);

    [LoggerMessage(Level = LogLevel.Information, Message = "Arama index'i hazır: {Index}, {Count} restoran yazıldı, alias çevrildi")]
    private static partial void LogRebuildFinished(ILogger logger, string index, int count);

    [LoggerMessage(Level = LogLevel.Error, Message = "Restoran {Id} index'e yazılamadı: {Status} {Reason}")]
    private static partial void LogDocumentRejected(ILogger logger, string id, int status, string reason);
}
