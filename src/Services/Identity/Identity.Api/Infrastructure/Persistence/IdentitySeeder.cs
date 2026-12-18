using Microsoft.AspNetCore.Identity;

namespace Identity.Api.Infrastructure.Persistence;

internal static partial class IdentitySeeder
{
    // owner@ hesabının sabit id'si. Restoran servisinin örnek restoranları bu id'yi sahip olarak kullanır
    // (RestaurantSeeder.DevOwnerId); servisler birbirinin veritabanını göremediği için id iki tarafta da sabit yazılır.
    public static readonly Guid DevOwnerId = Guid.Parse("0d3c6a2e-5f1b-4c7a-9e8d-000000000001");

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
        (string Email, string Role, Guid? Id)[] accounts =
        [
            ("customer@fooddispatch.local", Roles.Customer, null),
            ("owner@fooddispatch.local", Roles.RestaurantOwner, DevOwnerId),
            ("courier@fooddispatch.local", Roles.Courier, null),
        ];

        foreach (var (email, role, id) in accounts)
        {
            if (await users.FindByEmailAsync(email) is not null)
                continue;

            var user = new IdentityUser<Guid> { UserName = email, Email = email };
            if (id is not null)
                user.Id = id.Value;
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
