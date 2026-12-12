using FluentValidation;

namespace Restaurant.Api.Features.CreateRestaurant;

// Girdi doğrulaması: isteğin şekli. İş kuralları aggregate'te (notes.md: girdi doğrulaması ve domain invariant'ı).
internal sealed class CreateRestaurantValidator : AbstractValidator<CreateRestaurantCommand>
{
    public CreateRestaurantValidator()
    {
        RuleFor(c => c.Name).NotEmpty().MaximumLength(200);
        RuleFor(c => c.Latitude).InclusiveBetween(-90, 90);
        RuleFor(c => c.Longitude).InclusiveBetween(-180, 180);

        // Şekil kontrolü: NTS'nin poligon kurabilmesi için gereken en az şey.
        // Kendini kesme, konumun bölge içinde olması gibi kurallar aggregate'te.
        // Cascade.Stop: ilk hatada durur; sonraki kurallar bozuk veriye (ör. null nokta) dokunmaz.
        RuleFor(c => c.DeliveryZone)
            .Cascade(CascadeMode.Stop)
            .NotEmpty()
            .Must(ring => ring.Count >= 4).WithMessage("Teslimat bölgesi en az 4 noktadan oluşmalı (ilk ve son nokta aynı).")
            .Must(ring => ring.All(p => p is { Count: 2 } && p[0] is >= -180 and <= 180 && p[1] is >= -90 and <= 90))
                .WithMessage("Her nokta [boylam, enlem] olmalı; boylam -180..180, enlem -90..90.")
            .Must(ring => ring[0].SequenceEqual(ring[^1])).WithMessage("Teslimat bölgesi kapalı olmalı: ilk ve son nokta aynı.");
    }
}
