using BuildingBlocks.Domain;
using Restaurant.Domain.Restaurants.Events;
using System;
using System.Collections.Generic;
using System.Text;
using System.Xml.Linq;

namespace Restaurant.Domain.Restaurants
{
    public sealed class Restaurant : AggregateRoot<Guid>
    {
        private readonly List<MenuItem> _menu = [];

        public string Name { get; private set; }
        public GeoLocation Location { get; private set; }
        public bool IsOpen { get; private set; }
        public IReadOnlyList<MenuItem> Menu => _menu.AsReadOnly();

        private Restaurant(Guid id, string name, GeoLocation location)
        {
            Id = id;
            Name = name;
            Location = location;
            IsOpen = false;
        }

        // Sadece EF Core için: veritabanından okurken nesneyi bununla kurar, alanları sonra doldurur.
        private Restaurant()
        {
            Name = null!;
            Location = null!;
        }


        public static Result<Restaurant> Create(string name, GeoLocation location)
        {
            if (string.IsNullOrWhiteSpace(name))
                return Result.Failure<Restaurant>(RestaurantErrors.EmptyName);

            return Result.Success(new Restaurant(Guid.NewGuid(), name.Trim(), location));
        }

        public Result<MenuItem> AddMenuItem(string name, Money price)
        {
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

        public Result Open()
        {
            if (IsOpen)
                return Result.Success();

            if (!_menu.Any(i => i.IsAvailable))
                return Result.Failure(RestaurantErrors.NoAvailableItems);

            IsOpen = true;
            return Result.Success();
        }

        public Result Close()
        {
            IsOpen = false;
            return Result.Success();
        }

        public Result MarkUnavailable(Guid menuItemId)
        {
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

        public Result MarkAvailable(Guid menuItemId)
        {
            var item = _menu.Find(i => i.Id == menuItemId);
            if (item is null)
                return Result.Failure(RestaurantErrors.MenuItemNotFound);

            if (item.IsAvailable)
                return Result.Success();

            item.MarkAvailable();
            Raise(new MenuUpdated(Id, DateTimeOffset.UtcNow));
            return Result.Success();
        }

        public Result ChangePrice(Guid menuItemId, Money newPrice)
        {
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
