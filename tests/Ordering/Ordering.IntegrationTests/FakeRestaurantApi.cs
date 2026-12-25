using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;

namespace Ordering.IntegrationTests;

// Restaurant servisinin yerine geçen sahte HTTP handler. Gerçek RestaurantClient bununla konuşur:
// JSON okuma, hata eşleme ve timeout gerçekten test edilir, sadece ağın öbür ucu sahtedir.
// Her test kendi restoran Id'siyle çalıştığı için testler birbirini etkilemez.
public sealed class FakeRestaurantApi : HttpMessageHandler
{
    private readonly ConcurrentDictionary<Guid, Func<CancellationToken, Task<HttpResponseMessage>>> _responses = new();

    public void Returns(RestaurantStub restaurant) =>
        _responses[restaurant.Id] = _ => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = JsonContent.Create(restaurant),
        });

    public void Fails(Guid restaurantId, HttpStatusCode status) =>
        _responses[restaurantId] = _ => Task.FromResult(new HttpResponseMessage(status));

    // Bağlantı kurulamıyor (servis kapalı).
    public void IsUnreachable(Guid restaurantId) =>
        _responses[restaurantId] = _ => throw new HttpRequestException("Connection refused");

    // Cevap hiç gelmiyor: istemcinin timeout'u devreye girmeli.
    public void Hangs(Guid restaurantId) =>
        _responses[restaurantId] = async ct =>
        {
            await Task.Delay(Timeout.Infinite, ct);
            return new HttpResponseMessage(HttpStatusCode.OK);
        };

    public bool WasCalledFor(Guid restaurantId) => _called.ContainsKey(restaurantId);

    private readonly ConcurrentDictionary<Guid, bool> _called = new();

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        // Beklenen adres: /restaurants/{id}
        var segments = request.RequestUri!.AbsolutePath.Trim('/').Split('/');
        if (segments is ["restaurants", var id] && Guid.TryParse(id, out var restaurantId))
        {
            _called[restaurantId] = true;
            if (_responses.TryGetValue(restaurantId, out var respond))
                return respond(cancellationToken);
        }

        return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound));
    }
}

// Restaurant'ın GET /restaurants/{id} yanıtının biçimi. Ordering'in kullanmadığı alanlar da var:
// tolerant reader'ın fazla alanları görmezden geldiği de böylece test edilir.
public sealed record RestaurantStub(
    Guid Id,
    string Name,
    bool IsOpen,
    bool IsArchived,
    double Latitude,
    double Longitude,
    IReadOnlyList<double[]> DeliveryZone,
    IReadOnlyList<MenuItemStub> Menu);

public sealed record MenuItemStub(Guid Id, string Name, decimal Price, string Currency, bool IsAvailable);
