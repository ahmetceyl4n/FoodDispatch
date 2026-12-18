using BuildingBlocks.Domain;
using MediatR;
using Microsoft.AspNetCore.Identity;

namespace Identity.Api.Features.Register;

internal sealed class RegisterHandler(UserManager<IdentityUser<Guid>> users)
    : IRequestHandler<RegisterCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(RegisterCommand command, CancellationToken cancellationToken)
    {
        var user = new IdentityUser<Guid> { UserName = command.Email, Email = command.Email };

        // CreateAsync şifreyi hash'ler (PBKDF2), e-postanın benzersizliğini ve şifre kurallarını kontrol eder.
        var created = await users.CreateAsync(user, command.Password);
        if (!created.Succeeded)
            return Result.Failure<Guid>(ToError(created));

        await users.AddToRoleAsync(user, Roles.Customer);
        return Result.Success(user.Id);
    }

    // Identity'nin hata kodlarını bizim Result hatalarımıza çevirir.
    private static Error ToError(IdentityResult result)
    {
        if (result.Errors.Any(e => e.Code is nameof(IdentityErrorDescriber.DuplicateEmail) or nameof(IdentityErrorDescriber.DuplicateUserName)))
            return Error.Conflict("Identity.EmailTaken", "Bu e-posta ile bir hesap zaten var.");

        // Kalanlar şifre kuralı ihlalleri (ör. çok kısa): girdi hatası olarak döner.
        return new ValidationError(new Dictionary<string, string[]>
        {
            [nameof(RegisterCommand.Password)] = result.Errors.Select(e => e.Description).ToArray(),
        });
    }
}
