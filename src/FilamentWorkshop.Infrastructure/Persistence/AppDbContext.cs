using FilamentWorkshop.Core.Accounts;
using FilamentWorkshop.Core.Catalog;
using FilamentWorkshop.Core.Circle;
using FilamentWorkshop.Core.Inventory;
using FilamentWorkshop.Core.Requests;
using FilamentWorkshop.Infrastructure.Accounts;
using FilamentWorkshop.Infrastructure.Catalog;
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

    public DbSet<PasswordReset> PasswordResets => Set<PasswordReset>();

    public DbSet<Filament> Filaments => Set<Filament>();

    public DbSet<SharingExclusion> SharingExclusions => Set<SharingExclusion>();

    public DbSet<Request> Requests => Set<Request>();

    public DbSet<CatalogVariant> CatalogVariants => Set<CatalogVariant>();

    internal DbSet<CatalogVersion> CatalogVersions => Set<CatalogVersion>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        // There is exactly one operator.
        builder.Entity<AppUser>()
            .HasIndex(user => user.IsOperator)
            .IsUnique()
            .HasFilter("\"IsOperator\" = 1");

        builder.Entity<Invitation>().HasIndex(invitation => invitation.TokenHash).IsUnique();

        // A reset link leaves with the account it is for.
        builder.Entity<PasswordReset>(reset =>
        {
            reset.HasIndex(entry => entry.TokenHash).IsUnique();
            reset.HasOne<AppUser>()
                .WithMany()
                .HasForeignKey(entry => entry.AccountId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        // A filament leaves with the account it belongs to.
        builder.Entity<Filament>()
            .HasOne<AppUser>()
            .WithMany()
            .HasForeignKey(filament => filament.OwnerId)
            .OnDelete(DeleteBehavior.Cascade);

        // A user's sharing leaves with their account, and so does every trace of a friend taken out of it.
        builder.Entity<SharingExclusion>(exclusion =>
        {
            exclusion.HasKey(entry => new { entry.OwnerId, entry.FriendId });
            exclusion.HasOne<AppUser>().WithMany().HasForeignKey(entry => entry.OwnerId).OnDelete(DeleteBehavior.Cascade);
            exclusion.HasOne<AppUser>().WithMany().HasForeignKey(entry => entry.FriendId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<Request>(request =>
        {
            request.Property(entry => entry.State).HasConversion<string>();

            // A request stays readable when its filament is deleted: it keeps its own copy of the details.
            request.HasOne<Filament>()
                .WithMany()
                .HasForeignKey(entry => entry.FilamentId)
                .OnDelete(DeleteBehavior.SetNull);

            // For now a request leaves with either account; deleting accounts will settle what remains of it.
            request.HasOne<AppUser>()
                .WithMany()
                .HasForeignKey(entry => entry.OwnerId)
                .OnDelete(DeleteBehavior.Cascade);
            request.HasOne<AppUser>()
                .WithMany()
                .HasForeignKey(entry => entry.RequesterId)
                .OnDelete(DeleteBehavior.Cascade);

            request.HasIndex(entry => new { entry.RequesterId, entry.FilamentId });
        });

        // The catalogue is a copy of the snapshot that ships with the application, replaced as a whole.
        builder.Entity<CatalogVariant>(variant =>
        {
            variant.OwnsMany(entry => entry.Sizes, size =>
            {
                size.ToTable("CatalogSizes");
                size.WithOwner().HasForeignKey("VariantId");
                size.Property<int>("Id").ValueGeneratedOnAdd();
                size.HasKey("Id");
            });
        });
    }
}
