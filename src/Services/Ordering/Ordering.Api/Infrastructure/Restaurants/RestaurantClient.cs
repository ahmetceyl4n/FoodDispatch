using System.Net;
using System.Net.Http.Json;
using BuildingBlocks.Domain;

namespace Ordering.Api.Infrastructure.Restaurants;

// Restaurant servisine senkron çağrı (ADR-0005, ADR-0019). Typed client: HttpClient'ı IHttpClientFactory verir,
// adres ve timeout Program.cs'de tek yerde ayarlanır. Ağ hatalarını exception olarak değil Result olarak döner.
internal sealed partial class RestaurantClient(HttpClient http, ILogger<RestaurantClient> logger)
{
    public async Task<Result<RestaurantMenu>> GetMenuAsync(Guid restaurantId, CancellationToken cancellationToken)
    {
        try
        {
            using var response = await http.GetAsync($"restaurants/{restaurantId}", cancellationToken);

            if (response.StatusCode == HttpStatusCode.NotFound)
                return Result.Failure<RestaurantMenu>(RestaurantClientErrors.NotFound);

            if (!response.IsSuccessStatusCode)
            {
                LogUnexpectedStatus(logger, (int)response.StatusCode, restaurantId);
                return Result.Failure<RestaurantMenu>(RestaurantClientErrors.Unavailable);
            }

            var menu = await response.Content.ReadFromJsonAsync<RestaurantMenu>(cancellationToken);
            return menu is null
                ? Result.Failure<RestaurantMenu>(RestaurantClientErrors.Unavailable)
                : Result.Success(menu);
        }
        catch (HttpRequestException ex)
        {
            // Bağlantı kurulamadı (servis kapalı, DNS yok).
            LogUnreachable(logger, ex, restaurantId);
            return Result.Failure<RestaurantMenu>(RestaurantClientErrors.Unavailable);
        }
        catch (TaskCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            // HttpClient.Timeout doldu. İstemci kendisi vazgeçtiyse (cancellationToken) bu bir hata değil, yukarı gider.
            LogTimedOut(logger, ex, restaurantId);
            return Result.Failure<RestaurantMenu>(RestaurantClientErrors.Unavailable);
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Restaurant returned {StatusCode} for restaurant {RestaurantId}.")]
    private static partial void LogUnexpectedStatus(ILogger logger, int statusCode, Guid restaurantId);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Restaurant could not be reached for restaurant {RestaurantId}.")]
    private static partial void LogUnreachable(ILogger logger, Exception exception, Guid restaurantId);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Restaurant did not answer in time for restaurant {RestaurantId}.")]
    private static partial void LogTimedOut(ILogger logger, Exception exception, Guid restaurantId);
}
