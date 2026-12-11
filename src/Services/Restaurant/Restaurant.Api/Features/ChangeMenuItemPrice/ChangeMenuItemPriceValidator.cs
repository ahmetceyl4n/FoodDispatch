using FluentValidation;

namespace Restaurant.Api.Features.ChangeMenuItemPrice;

internal sealed class ChangeMenuItemPriceValidator : AbstractValidator<ChangeMenuItemPriceCommand>
{
    public ChangeMenuItemPriceValidator()
    {
        RuleFor(c => c.Price).GreaterThan(0);
        RuleFor(c => c.Currency).NotEmpty().Length(3);
    }
}
