using System.Text.Json;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Logging;

namespace BuildingBlocks.Infrastructure.Caching;

public static partial class DistributedCacheExtensions
{
    // Cache-aside: önce cache'e bak; yoksa factory ile asıl kaynaktan (Postgres) oku ve cache'e yaz.
    // Redis'e ulaşılamazsa hata loglanır ve asıl kaynaktan okunarak devam edilir (ADR-0010).
    // factory null dönerse (ör. kayıt yok) cache'e yazılmaz.
    public static async Task<T?> GetOrCreateAsync<T>(
        this IDistributedCache cache,
        string key,
        Func<CancellationToken, Task<T?>> factory,
        TimeSpan expiration,
        ILogger logger,
        CancellationToken cancellationToken)
        where T : class
    {
        ArgumentNullException.ThrowIfNull(factory);

        try
        {
            var cached = await cache.GetAsync(key, cancellationToken);
            if (cached is not null)
                return JsonSerializer.Deserialize<T>(cached);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
#pragma warning disable CA1031 // Redis hatası veya okunamayan eski veri: cache yokmuş gibi devam et.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            LogReadFailed(logger, ex, key);
        }

        var value = await factory(cancellationToken);
        if (value is null)
            return null;

        try
        {
            var options = new DistributedCacheEntryOptions { AbsoluteExpirationRelativeToNow = WithJitter(expiration) };
            await cache.SetAsync(key, JsonSerializer.SerializeToUtf8Bytes(value), options, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
#pragma warning disable CA1031 // Yazılamadıysa sorun değil: bir sonraki istek tekrar dener.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            LogWriteFailed(logger, ex, key);
        }

        return value;
    }

    // Süreye ±%10 rastgelelik: aynı anda yazılan kayıtların süresi aynı anda dolup
    // hepsi birden Postgres'e gitmesin.
    private static TimeSpan WithJitter(TimeSpan expiration)
    {
#pragma warning disable CA5394 // Güvenlik amaçlı değil, sadece süreleri dağıtmak için.
        var factor = 0.9 + (Random.Shared.NextDouble() * 0.2);
#pragma warning restore CA5394
        return expiration * factor;
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Cache read failed for {CacheKey}; falling back to the source.")]
    private static partial void LogReadFailed(ILogger logger, Exception exception, string cacheKey);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Cache write failed for {CacheKey}.")]
    private static partial void LogWriteFailed(ILogger logger, Exception exception, string cacheKey);
}
