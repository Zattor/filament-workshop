using Microsoft.EntityFrameworkCore;

namespace FilamentWorkshop.Infrastructure.Persistence;

/// <summary>
/// Maps the entities from Core directly; there is no second persistence model.
/// Mappings live next to this class.
/// </summary>
public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options);
