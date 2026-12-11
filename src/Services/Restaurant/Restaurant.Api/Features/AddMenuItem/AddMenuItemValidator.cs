using FluentValidation;

namespace Restaurant.Api.Features.AddMenuItem;

internal sealed class AddMenuItemValidator : AbstractValidator<AddMenuItemCommand>
{
    public AddMenuItemValidator()
    {
        RuleFor(c => c.Name).NotEmpty().MaximumLength(200);
        RuleFor(c => c.Price).GreaterThan(0);
        RuleFor(c => c.Currency).NotEmpty().Length(3);
    }
}
