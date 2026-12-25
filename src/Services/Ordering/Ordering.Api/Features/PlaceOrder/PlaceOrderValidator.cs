using FluentValidation;
using Ordering.Domain.Orders;

namespace Ordering.Api.Features.PlaceOrder;

// Biçim kontrolü: bozuk istek Restaurant'a gitmeden, alan bazlı hatalarla 400 döner.
// İş kuralları (birleşince 20'yi aşma, fiyat çakışması) Order'da; burada sadece erken ve okunur hata için tekrar var.
internal sealed class PlaceOrderValidator : AbstractValidator<PlaceOrderCommand>
{
    // Sepet satır sayısına bir üst sınır: dev bir istek Restaurant çağrısını ve döngüyü şişirmesin.
    public const int MaxLines = 50;

    public PlaceOrderValidator()
    {
        RuleFor(c => c.RestaurantId).NotEmpty();
        RuleFor(c => c.Items).NotEmpty().Must(items => items.Count <= MaxLines)
            .WithMessage($"Bir siparişte en fazla {MaxLines} satır olabilir.");
        RuleForEach(c => c.Items).ChildRules(item =>
        {
            item.RuleFor(i => i.MenuItemId).NotEmpty();
            item.RuleFor(i => i.Quantity).InclusiveBetween(1, Order.MaxQuantityPerItem);
        });
        RuleFor(c => c.AddressText).NotEmpty().MaximumLength(500);
        RuleFor(c => c.Latitude).InclusiveBetween(-90, 90);
        RuleFor(c => c.Longitude).InclusiveBetween(-180, 180);
    }
}
