using Microsoft.AspNetCore.Identity;

namespace Identity.Api.Infrastructure.Persistence;

internal static partial class IdentitySeeder
{
    // Roller her ortamda olmalı (kayıt "customer" rolünü atar); yoksa oluşturulur.
    public static async Task SeedRolesAsync(RoleManager<IdentityRole<Guid>> roles)
    {
        foreach (var role in Roles.All)
        {
            if (!await roles.RoleExistsAsync(role))
                await roles.CreateAsync(new IdentityRole<Guid>(role));
        }
    }

    // Sadece lokal: kayıt endpoint'i sadece müşteri açar; restoran sahibi ve kurye hesapları buradan gelir.
    // Şifre koda yazılmaz, config'ten (user-secrets / .env) okunur.
    public static async Task SeedDevelopmentUsersAsync(UserManager<IdentityUser<Guid>> users, string password, ILogger logger)
    {
        (string Email, string Role)[] accounts =
        [
            ("customer@fooddispatch.local", Roles.Customer),
            ("owner@fooddispatch.local", Roles.RestaurantOwner),
            ("courier@fooddispatch.local", Roles.Courier),
        ];

        foreach (var (email, role) in accounts)
        {
            if (await users.FindByEmailAsync(email) is not null)
                continue;

            var user = new IdentityUser<Guid> { UserName = email, Email = email };
            var created = await users.CreateAsync(user, password);
            if (!created.Succeeded)
                throw new InvalidOperationException($"Seed kullanıcısı oluşturulamadı ({email}): {created.Errors.First().Description}");

            await users.AddToRoleAsync(user, role);
            LogSeeded(logger, email, role);
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Seed kullanıcısı oluşturuldu: {Email} ({Role})")]
    private static partial void LogSeeded(ILogger logger, string email, string role);
}
