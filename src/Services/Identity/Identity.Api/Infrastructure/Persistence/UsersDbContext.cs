using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace Identity.Api.Infrastructure.Persistence;

// ASP.NET Identity'nin hazır tabloları: users, roles, user_roles, user_claims, user_logins, user_tokens, role_claims.
// Id tipi Guid: diğer servisler kullanıcıyı token'daki "sub" ile tanır, sıralı int yerine tahmin edilemeyen bir değer.
public sealed class UsersDbContext(DbContextOptions<UsersDbContext> options)
    : IdentityDbContext<IdentityUser<Guid>, IdentityRole<Guid>, Guid>(options)
{
    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        // Varsayılan "AspNetUsers" gibi adlar yerine kısa adlar; snake_case dönüşümü UseSnakeCaseNamingConvention'dan gelir.
        builder.Entity<IdentityUser<Guid>>().ToTable("users");
        builder.Entity<IdentityRole<Guid>>().ToTable("roles");
        builder.Entity<IdentityUserRole<Guid>>().ToTable("user_roles");
        builder.Entity<IdentityUserClaim<Guid>>().ToTable("user_claims");
        builder.Entity<IdentityUserLogin<Guid>>().ToTable("user_logins");
        builder.Entity<IdentityUserToken<Guid>>().ToTable("user_tokens");
        builder.Entity<IdentityRoleClaim<Guid>>().ToTable("role_claims");
    }
}
