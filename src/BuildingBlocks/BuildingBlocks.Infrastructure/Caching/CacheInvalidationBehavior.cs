using BuildingBlocks.Domain;
using MediatR;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Logging;

namespace BuildingBlocks.Infrastructure.Caching;

// Handler bittikten sonra çalışır. Sonuç başarılıysa (veri değişip kaydedildiyse)
// command'ın bildirdiği cache anahtarlarını siler. Başarısızsa hiçbir şey değişmemiştir, silmez.
// Outbox geldiğinde (ADR-0010) değişecek tek yer burası.
public sealed partial class CacheInvalidationBehavior<TRequest, TResponse>(
    IDistributedCache cache, ILogger<CacheInvalidationBehavior<TRequest, TResponse>> logger)
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : IInvalidatesCache
    where TResponse : Result
{
    public async Task<TResponse> Handle(
        TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
    {
        var response = await next(cancellationToken);
        if (response.IsFailure)
            return response;

        foreach (var key in request.CacheKeys)
        {
            try
            {
                // CancellationToken verilmez: veri zaten kaydedildi, istemci bağlantıyı kopardı diye silme yarım kalmasın.
                await cache.RemoveAsync(key, CancellationToken.None);
            }
#pragma warning disable CA1031 // Redis'in her türlü hatası yutulur: veri Postgres'e kaydedildi, yanlış kopyayı yedek süre düzeltir.
            catch (Exception ex)
#pragma warning restore CA1031
            {
                LogRemoveFailed(logger, ex, key);
            }
        }

        return response;
    }

    [LoggerMessage(Level = LogLevel.Warning,
        Message = "Cache key {CacheKey} could not be removed; stale data will live until its expiration.")]
    private static partial void LogRemoveFailed(ILogger logger, Exception exception, string cacheKey);
}
