using FluentValidation;
using Restaurant.Api.Spatial;

namespace Restaurant.Api.Features.CreateRestaurant;

// Girdi doğrulaması: isteğin şekli. İş kuralları aggregate'te (notes.md: girdi doğrulaması ve domain invariant'ı).
internal sealed class CreateRestaurantValidator : AbstractValidator<CreateRestaurantCommand>
{
    public CreateRestaurantValidator()
    {
        RuleFor(c => c.Name).NotEmpty().MaximumLength(200);
        RuleFor(c => c.Latitude).InclusiveBetween(-90, 90);
        RuleFor(c => c.Longitude).InclusiveBetween(-180, 180);
        RuleFor(c => c.DeliveryZone).ValidDeliveryZoneRing();
    }
}
