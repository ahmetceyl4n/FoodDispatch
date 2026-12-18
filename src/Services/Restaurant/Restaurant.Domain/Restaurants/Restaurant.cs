using BuildingBlocks.Domain;
using NetTopologySuite.Geometries;
using Restaurant.Domain.Restaurants.Events;

namespace Restaurant.Domain.Restaurants
{
    public sealed class Restaurant : AggregateRoot<Guid>
    {
        private readonly List<MenuItem> _menu = [];

        // Restoranı açan kullanıcı (token'daki "sub"). Yazma işlemlerini sadece o yapabilir (ADR-0017).
        public Guid OwnerId { get; private set; }
        public string Name { get; private set; }
        // Konum ve teslimat bölgesi PostGIS'te saklanır (ADR-0011). SRID 4326: GPS koordinatları, X = boylam, Y = enlem.
        public Point Location { get; private set; }
        public Polygon DeliveryZone { get; private set; }
        public bool IsOpen { get; private set; }
        // Soft delete (ADR-0012): kayıt durur, listede çıkmaz, açılamaz.
        public bool IsArchived { get; private set; }
        public IReadOnlyList<MenuItem> Menu => _menu.AsReadOnly();

        private Restaurant(Guid id, Guid ownerId, string name, Point location, Polygon deliveryZone)
        {
            Id = id;
            OwnerId = ownerId;
            Name = name;
            Location = location;
            DeliveryZone = deliveryZone;
            IsOpen = false;
        }

        // Sadece EF Core için: veritabanından okurken nesneyi bununla kurar, alanları sonra doldurur.
        private Restaurant()
        {
            Name = null!;
            Location = null!;
            DeliveryZone = null!;
        }


        public static Result<Restaurant> Create(Guid ownerId, string name, Point location, Polygon deliveryZone)
        {
            // Guid.Empty "sahip yok" demek: handler'daki bir hata sahipsiz restoran oluşturmasın.
            if (ownerId == Guid.Empty)
                return Result.Failure<Restaurant>(RestaurantErrors.EmptyOwner);

            if (string.IsNullOrWhiteSpace(name))
                return Result.Failure<Restaurant>(RestaurantErrors.EmptyName);

            var placeCheck = ValidatePlace(location, deliveryZone);
            if (placeCheck.IsFailure)
                return Result.Failure<Restaurant>(placeCheck.Error);

            // NTS şekilleri değiştirilebilir; dışarıdaki referans sonradan oynanırsa aggregate etkilenmesin diye kopya saklanır.
            var restaurant = new Restaurant(
                Guid.NewGuid(), ownerId, name.Trim(), (Point)location.Copy(), (Polygon)deliveryZone.Copy());

            // Id ancak nesne oluşunca belli; event bu yüzden constructor'dan sonra üretilir.
            restaurant.Raise(new RestaurantCreated(restaurant.Id, DateTimeOffset.UtcNow));
            return Result.Success(restaurant);
        }

        public Result Rename(Guid actorId, string name)
        {
            if (!IsOwner(actorId))
                return Result.Failure(RestaurantErrors.NotOwner);

            if (string.IsNullOrWhiteSpace(name))
                return Result.Failure(RestaurantErrors.EmptyName);

            var trimmed = name.Trim();
            // Her event arama index'ine bir yazma demek (ADR-0013); değişmeyen şey için event üretilmez.
            if (trimmed == Name)
                return Result.Success();

            Name = trimmed;
            Raise(new RestaurantRenamed(Id, DateTimeOffset.UtcNow));
            return Result.Success();
        }

        // Konum ve bölge birlikte değişir: "konum bölgenin içinde" kuralı ikisine birden bakar.
        public Result Relocate(Guid actorId, Point location, Polygon deliveryZone)
        {
            if (!IsOwner(actorId))
                return Result.Failure(RestaurantErrors.NotOwner);

            var placeCheck = ValidatePlace(location, deliveryZone);
            if (placeCheck.IsFailure)
                return placeCheck;

            Location = (Point)location.Copy();
            DeliveryZone = (Polygon)deliveryZone.Copy();
            Raise(new RestaurantRelocated(Id, DateTimeOffset.UtcNow));
            return Result.Success();
        }

        // Arşivlenen restoran sipariş almasın diye kapanır. Tekrar çağrılırsa bir şey değişmez.
        // Açık restoran arşivlenince ayrıca RestaurantClosed üretilmez: okuyan taraf güncel durumu okur.
        public Result Archive(Guid actorId)
        {
            if (!IsOwner(actorId))
                return Result.Failure(RestaurantErrors.NotOwner);

            if (IsArchived)
                return Result.Success();

            IsArchived = true;
            IsOpen = false;
            Raise(new RestaurantArchived(Id, DateTimeOffset.UtcNow));
            return Result.Success();
        }

        // Arşivden çıkan restoran kapalı kalır; açmak ayrı bir karar (Open).
        public Result Unarchive(Guid actorId)
        {
            if (!IsOwner(actorId))
                return Result.Failure(RestaurantErrors.NotOwner);

            if (!IsArchived)
                return Result.Success();

            IsArchived = false;
            Raise(new RestaurantUnarchived(Id, DateTimeOffset.UtcNow));
            return Result.Success();
        }

        private const int Wgs84Srid = 4326;

        // Create ve Relocate aynı kuralları kullanır.
        private static Result ValidatePlace(Point location, Polygon deliveryZone)
        {
            if (location.SRID != Wgs84Srid || !IsValidCoordinate(location.X, location.Y))
                return Result.Failure(RestaurantErrors.InvalidLocation);

            // IsValid: halka kapalı mı, kendini kesiyor mu, en az 3 farklı köşe var mı.
            if (deliveryZone.SRID != Wgs84Srid || !deliveryZone.IsValid ||
                !deliveryZone.Coordinates.All(c => IsValidCoordinate(c.X, c.Y)))
                return Result.Failure(RestaurantErrors.InvalidDeliveryZone);

            if (!deliveryZone.Contains(location))
                return Result.Failure(RestaurantErrors.LocationOutsideDeliveryZone);

            return Result.Success();
        }

        // NaN karşılaştırmalarda hep false döner, aralık kontrolünden kaçar; ayrıca kontrol edilir.
        private static bool IsValidCoordinate(double longitude, double latitude) =>
            !double.IsNaN(longitude) && !double.IsNaN(latitude) &&
            longitude is >= -180 and <= 180 && latitude is >= -90 and <= 90;

        // Her yazma metodunun ilk kontrolü (ADR-0017). Diğer kurallardan önce çalışır: sahibi olmayan,
        // restoran hakkında başka bir bilgi (arşivli mi, şu ürün var mı) öğrenmesin.
        private bool IsOwner(Guid actorId) => actorId == OwnerId;

        public Result<MenuItem> AddMenuItem(Guid actorId, string name, Money price)
        {
            if (!IsOwner(actorId))
                return Result.Failure<MenuItem>(RestaurantErrors.NotOwner);

            if (string.IsNullOrWhiteSpace(name))
                return Result.Failure<MenuItem>(RestaurantErrors.EmptyName);

            var trimmed = name.Trim();

            if (_menu.Any(i => string.Equals(i.Name, trimmed, StringComparison.OrdinalIgnoreCase)))
                return Result.Failure<MenuItem>(RestaurantErrors.DuplicateMenuItem);

            if (_menu.Count > 0 && _menu[0].Price.Currency != price.Currency)
                return Result.Failure<MenuItem>(RestaurantErrors.CurrencyMismatch);

            var item = new MenuItem(Guid.NewGuid(), trimmed, price);
            _menu.Add(item);
            Raise(new MenuUpdated(Id, DateTimeOffset.UtcNow));

            return Result.Success(item);
        }

        public Result Open(Guid actorId)
        {
            if (!IsOwner(actorId))
                return Result.Failure(RestaurantErrors.NotOwner);

            if (IsOpen)
                return Result.Success();

            if (IsArchived)
                return Result.Failure(RestaurantErrors.RestaurantArchived);

            if (!_menu.Any(i => i.IsAvailable))
                return Result.Failure(RestaurantErrors.NoAvailableItems);

            IsOpen = true;
            Raise(new RestaurantOpened(Id, DateTimeOffset.UtcNow));
            return Result.Success();
        }

        public Result Close(Guid actorId)
        {
            if (!IsOwner(actorId))
                return Result.Failure(RestaurantErrors.NotOwner);

            if (!IsOpen)
                return Result.Success();

            IsOpen = false;
            Raise(new RestaurantClosed(Id, DateTimeOffset.UtcNow));
            return Result.Success();
        }

        public Result MarkUnavailable(Guid actorId, Guid menuItemId)
        {
            if (!IsOwner(actorId))
                return Result.Failure(RestaurantErrors.NotOwner);

            var item = _menu.Find(i => i.Id == menuItemId);
            if (item is null)
                return Result.Failure(RestaurantErrors.MenuItemNotFound);

            if (!item.IsAvailable)
                return Result.Success();

            if (IsOpen && _menu.Count(i => i.IsAvailable) == 1)
                return Result.Failure(RestaurantErrors.LastAvailableItem);

            item.MarkUnavailable();
            Raise(new MenuUpdated(Id, DateTimeOffset.UtcNow));
            return Result.Success();
        }

        public Result MarkAvailable(Guid actorId, Guid menuItemId)
        {
            if (!IsOwner(actorId))
                return Result.Failure(RestaurantErrors.NotOwner);

            var item = _menu.Find(i => i.Id == menuItemId);
            if (item is null)
                return Result.Failure(RestaurantErrors.MenuItemNotFound);

            if (item.IsAvailable)
                return Result.Success();

            item.MarkAvailable();
            Raise(new MenuUpdated(Id, DateTimeOffset.UtcNow));
            return Result.Success();
        }

        public Result ChangePrice(Guid actorId, Guid menuItemId, Money newPrice)
        {
            if (!IsOwner(actorId))
                return Result.Failure(RestaurantErrors.NotOwner);

            var item = _menu.Find(i => i.Id == menuItemId);
            if (item is null)
                return Result.Failure(RestaurantErrors.MenuItemNotFound);

            if (item.Price.Currency != newPrice.Currency)
                return Result.Failure(RestaurantErrors.CurrencyMismatch);

            if (item.Price == newPrice)
                return Result.Success();

            item.ChangePrice(newPrice);
            Raise(new MenuUpdated(Id, DateTimeOffset.UtcNow));
            return Result.Success();
        }
    }
}
