using FluentValidation;

namespace Restaurant.Api.Features.UpdateRestaurantDetails;

internal sealed class UpdateRestaurantDetailsValidator : AbstractValidator<UpdateRestaurantDetailsCommand>
{
    public UpdateRestaurantDetailsValidator() => RuleFor(c => c.Name).NotEmpty().MaximumLength(200);
}
