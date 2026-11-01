using System.Reflection;
using HotelRental.Application.Abstractions;
using HotelRental.Domain.Auditing;
using HotelRental.Domain.Common;
using HotelRental.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace HotelRental.Infrastructure.Persistence;

public sealed partial class HotelRentalDbContext(DbContextOptions<HotelRentalDbContext> options)
    : IdentityDbContext<ApplicationUser, ApplicationRole, Guid>(options), IApplicationDbContext
{
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        configurationBuilder.Properties<Enum>().HaveConversion<string>().HaveMaxLength(50);
    }

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<ApplicationUser>(user =>
        {
            user.ToTable("users");
            user.Property(u => u.DisplayName).HasMaxLength(150);
        });
        builder.Entity<ApplicationRole>().ToTable("roles");
        builder.Entity<IdentityUserRole<Guid>>().ToTable("user_roles");
        builder.Entity<IdentityUserClaim<Guid>>().ToTable("user_claims");
        builder.Entity<IdentityUserLogin<Guid>>().ToTable("user_logins");
        builder.Entity<IdentityRoleClaim<Guid>>().ToTable("role_claims");
        builder.Entity<IdentityUserToken<Guid>>().ToTable("user_tokens");

        builder.ApplyConfigurationsFromAssembly(Assembly.GetExecutingAssembly());
        ApplyConventions(builder);
    }

    private static void ApplyConventions(ModelBuilder builder)
    {
        foreach (var entityType in builder.Model.GetEntityTypes().Where(t => t.BaseType is null).ToList())
        {
            var clrType = entityType.ClrType;

            if (typeof(AuditableEntity).IsAssignableFrom(clrType))
            {
                builder.Entity(clrType).Property(nameof(AuditableEntity.RowVersion))
                    .IsRowVersion()
                    .HasColumnName("xmin")
                    .HasColumnType("xid");
                builder.Entity(clrType).Property(nameof(AuditableEntity.CreatedBy)).HasMaxLength(256);
                builder.Entity(clrType).Property(nameof(AuditableEntity.UpdatedBy)).HasMaxLength(256);
            }

            if (typeof(ISoftDeletable).IsAssignableFrom(clrType))
            {
                builder.Entity(clrType).HasQueryFilter(SoftDeleteFilter(clrType));
                builder.Entity(clrType).Property(nameof(ISoftDeletable.DeletedBy)).HasMaxLength(256);
            }

            foreach (var property in entityType.GetProperties())
            {
                if (property.ClrType == typeof(decimal) || property.ClrType == typeof(decimal?))
                {
                    if (property.GetColumnType() is null)
                    {
                        property.SetColumnType("numeric(18,2)");
                    }
                }
            }
        }
    }

    private static System.Linq.Expressions.LambdaExpression SoftDeleteFilter(Type type)
    {
        var parameter = System.Linq.Expressions.Expression.Parameter(type, "e");
        var body = System.Linq.Expressions.Expression.Not(
            System.Linq.Expressions.Expression.Property(parameter, nameof(ISoftDeletable.IsDeleted)));
        return System.Linq.Expressions.Expression.Lambda(body, parameter);
    }
}
