namespace BuildingBlocks.Infrastructure.Caching;

// Bu arayüzü taşıyan bir command başarılı olunca CacheInvalidationBehavior
// buradaki anahtarları cache'ten siler (ADR-0010). Handler'ın silmeyi hatırlaması gerekmez.
public interface IInvalidatesCache
{
    IEnumerable<string> CacheKeys { get; }
}
