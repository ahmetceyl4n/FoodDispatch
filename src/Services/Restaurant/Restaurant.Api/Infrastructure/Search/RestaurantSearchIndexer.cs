using System.Text.Json;
using BuildingBlocks.Infrastructure.Persistence;
using BuildingBlocks.Infrastructure.Persistence.Outbox;
using Elastic.Clients.Elasticsearch;
using Microsoft.EntityFrameworkCore;
using Restaurant.Api.Infrastructure.Persistence;

namespace Restaurant.Api.Infrastructure.Search;

// Outbox'taki restoran event'lerini okuyup Elasticsearch'teki dokümanları günceller (ADR-0013, ADR-0014).
// API'den bağımsız arka planda çalışır: Elasticsearch kapalıysa API açık kalır, satırlar outbox'ta birikir.
internal sealed partial class RestaurantSearchIndexer(
    IServiceScopeFactory scopeFactory,
    ElasticsearchClient elastic,
    ILogger<RestaurantSearchIndexer> logger) : BackgroundService
{
    private const int BatchSize = 50;
    private const int MaxAttempts = 5;
    private static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(1);
    // Tur takılırsa kilitler sonsuza kadar tutulmasın.
    private static readonly TimeSpan BatchTimeout = TimeSpan.FromSeconds(30);
    // Hata sonrası bekleme her seferinde ikiye katlanır (exponential backoff), 60 sn'de sabitlenir.
    private static readonly TimeSpan InitialRetryDelay = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan MaxRetryDelay = TimeSpan.FromSeconds(60);

    private TimeSpan _retryDelay = InitialRetryDelay;
    private bool _indexReady;

    // ── 1. Döngü ─────────────────────────────────────────────
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                // Önce index'i kodun beklediği hâle getir (gerekirse oluştur, doldur, alias'ı çevir).
                // Bitene kadar outbox işlenmez: bu sırada gelen değişiklikler outbox'ta bekler, kaybolmaz.
                if (!_indexReady)
                {
                    await EnsureIndexAsync(stoppingToken);
                    _indexReady = true;
                }

                var processed = await ProcessBatchAsync(stoppingToken);
                _retryDelay = InitialRetryDelay; // tur başarılı → backoff sıfırlanır

                // Tam dolu tur geldiyse arkada daha satır var: beklemeden devam et.
                if (processed == BatchSize)
                    continue;

                await Task.Delay(PollInterval, stoppingToken);
            }
            // Uygulama kapanırken gelen iptal hariç her hata: döngü ölmesin (ölürse tüm uygulama kapanır).
            // Tur süre sınırının (BatchTimeout) iptali de buraya düşer.
            catch (Exception ex) when (ex is not OperationCanceledException || !stoppingToken.IsCancellationRequested)
            {
                LogRetrying(logger, ex, _retryDelay);
                await Task.Delay(_retryDelay, stoppingToken);
                var doubled = _retryDelay * 2;
                _retryDelay = doubled > MaxRetryDelay ? MaxRetryDelay : doubled;
            }
        }
    }

    private async Task EnsureIndexAsync(CancellationToken ct)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<RestaurantDbContext>();
        await ElasticsearchIndexInitializer.EnsureCurrentIndexAsync(elastic, db, logger, ct);
    }

    // ── 2. Bir tur ───────────────────────────────────────────
    // İşlenen satır sayısını döner. Elasticsearch kapalıysa exception fırlatır: transaction commit edilmeden
    // dispose edilir (rollback), hiçbir satırın deneme sayısı artmaz, kilitler bırakılır.
    private async Task<int> ProcessBatchAsync(CancellationToken stoppingToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
        timeout.CancelAfter(BatchTimeout);
        var ct = timeout.Token;

        // BackgroundService singleton, DbContext scoped: her tura yeni scope → yeni DbContext.
        await using var scope = scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<RestaurantDbContext>();

        // Kilit transaction boyunca sürer; LockNextBatchAsync transaction dışında anlamsız.
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var messages = await db.LockNextBatchAsync(BatchSize, MaxAttempts, ct);
        if (messages.Count == 0)
            return 0;

        // Aynı restoranın birden fazla satırı varsa tek yükleme, tek yazma.
        foreach (var group in messages.GroupBy(RestaurantIdOf))
        {
            var error = await IndexRestaurantAsync(db, group.Key, ct);
            foreach (var message in group)
            {
                if (error is null)
                    message.MarkProcessed(DateTimeOffset.UtcNow);
                else
                    message.MarkFailed(error);
            }
        }

        await db.SaveChangesAsync(ct); // processed_at / attempt_count / error
        await tx.CommitAsync(ct);      // kilitler bırakılır
        return messages.Count;
    }

    // Outbox satırının içeriği: {"RestaurantId":"...","OccurredAt":"..."}
    private static Guid RestaurantIdOf(OutboxMessage message)
    {
        using var json = JsonDocument.Parse(message.Content);
        return json.RootElement.GetProperty("RestaurantId").GetGuid();
    }

    // ── 3. Tek restoran ──────────────────────────────────────
    // Hata yoksa null; satırın kendisinden kaynaklanan hatada mesaj döner (MarkFailed).
    // Elasticsearch'e ulaşılamıyorsa ElasticsearchUnavailableException fırlatır (satırlar suçlanmaz).
    private async Task<string?> IndexRestaurantAsync(RestaurantDbContext db, Guid restaurantId, CancellationToken ct)
    {
        // AsNoTracking şart: takip edilseydi SaveChanges'te AggregateVersionInterceptor bu restoranın
        // versiyonunu boşuna artırır, restoranı o an düzenleyen kullanıcı 409 alırdı.
        var row = await db.Restaurants
            .AsNoTracking()
            .Where(r => r.Id == restaurantId)
            .Select(r => new { Restaurant = r, Version = EF.Property<long>(r, AggregateVersionInterceptor.VersionProperty) })
            .SingleOrDefaultAsync(ct);

        if (row is null)
            return $"Restoran bulunamadı: {restaurantId}";

        // External versiyon: Elasticsearch elindekinden küçük ya da eşit versiyonu reddeder (409).
        var document = RestaurantSearchDocument.From(row.Restaurant);
        // Alias'a değil kodun beklediği index'e yaz (reindex sırasında alias henüz eskiyi gösteriyor olabilir).
        var response = await elastic.IndexAsync(document, RestaurantSearchIndex.CurrentName, restaurantId, i => i
            .Version(row.Version)
            .VersionType(VersionType.External), ct);

        if (response.IsValidResponse)
            return null;

        var status = response.ApiCallDetails.HttpStatusCode;
        if (status == 409)
            return null; // aynı ya da daha yeni versiyon zaten orada: doğru veri yerinde
        if (status is null or 429 or >= 500)
            throw new ElasticsearchUnavailableException(response.DebugInformation); // sistem sorunu
        return response.DebugInformation; // bu dokümanla ilgili sorun (ör. 400)
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Arama indexer'ı hata aldı, {Delay} sonra tekrar denenecek")]
    private static partial void LogRetrying(ILogger logger, Exception ex, TimeSpan delay);
}

// Elasticsearch'e ulaşılamıyor, aşırı yüklü ya da hazır değil: sorun satırda değil sistemde.
internal sealed class ElasticsearchUnavailableException(string message) : Exception(message);
