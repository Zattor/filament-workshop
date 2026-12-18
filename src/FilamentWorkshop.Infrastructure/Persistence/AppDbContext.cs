using FilamentWorkshop.Core.Accounts;
using FilamentWorkshop.Infrastructure.Accounts;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace FilamentWorkshop.Infrastructure.Persistence;

/// <summary>
/// Maps the entities from Core directly; there is no second persistence model.
/// Mappings live next to this class.
/// </summary>
public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : IdentityUserContext<AppUser, Guid>(options)
{
    public DbSet<Invitation> Invitations => Set<Invitation>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        // There is exactly one operator.
        builder.Entity<AppUser>()
            .HasIndex(user => user.IsOperator)
            .IsUnique()
            .HasFilter("\"IsOperator\" = 1");

        builder.Entity<Invitation>().HasIndex(invitation => invitation.TokenHash).IsUnique();
    }
}
