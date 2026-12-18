using FluentValidation;

namespace Identity.Api.Features.Register;

// İsteğin şekli. Şifre kuralları (uzunluk) ASP.NET Identity'nin ayarlarında; burada tekrar edilmez.
internal sealed class RegisterValidator : AbstractValidator<RegisterCommand>
{
    public RegisterValidator()
    {
        RuleFor(c => c.Email).NotEmpty().EmailAddress().MaximumLength(256);
        RuleFor(c => c.Password).NotEmpty();
    }
}
