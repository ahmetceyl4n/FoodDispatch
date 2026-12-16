using FluentValidation;

namespace Restaurant.Api.Features.SearchRestaurants;

internal sealed class SearchRestaurantsValidator : AbstractValidator<SearchRestaurantsQuery>
{
    public const int MaxPageSize = 50;

    // Elasticsearch varsayılan olarak ilk 10.000 sonuçtan ötesine from/size ile inmez (max_result_window).
    private const int MaxResultWindow = 10_000;

    public SearchRestaurantsValidator()
    {
        RuleFor(q => q.Q).MaximumLength(100);
        RuleFor(q => q.Latitude).InclusiveBetween(-90, 90);
        RuleFor(q => q.Longitude).InclusiveBetween(-180, 180);
        RuleFor(q => q.Page).GreaterThanOrEqualTo(1);
        RuleFor(q => q.PageSize).InclusiveBetween(1, MaxPageSize);
        RuleFor(q => q)
            .Must(q => (long)q.Page * q.PageSize <= MaxResultWindow)
            .WithName("Page")
            .WithMessage($"En fazla ilk {MaxResultWindow} sonuç sayfalanabilir; aramayı daraltın.");
    }
}
