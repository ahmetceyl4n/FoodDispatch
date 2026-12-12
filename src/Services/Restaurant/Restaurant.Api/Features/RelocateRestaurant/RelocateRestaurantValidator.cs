using FluentValidation;
using Restaurant.Api.Spatial;

namespace Restaurant.Api.Features.RelocateRestaurant;

internal sealed class RelocateRestaurantValidator : AbstractValidator<RelocateRestaurantCommand>
{
    public RelocateRestaurantValidator()
    {
        RuleFor(c => c.Latitude).InclusiveBetween(-90, 90);
        RuleFor(c => c.Longitude).InclusiveBetween(-180, 180);
        RuleFor(c => c.DeliveryZone).ValidDeliveryZoneRing();
    }
}
