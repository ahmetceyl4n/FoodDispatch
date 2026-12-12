using FluentValidation;

namespace Restaurant.Api.Features.ListRestaurantsForLocation;

internal sealed class ListRestaurantsForLocationValidator : AbstractValidator<ListRestaurantsForLocationQuery>
{
    public ListRestaurantsForLocationValidator()
    {
        RuleFor(q => q.Latitude).InclusiveBetween(-90, 90);
        RuleFor(q => q.Longitude).InclusiveBetween(-180, 180);
    }
}
