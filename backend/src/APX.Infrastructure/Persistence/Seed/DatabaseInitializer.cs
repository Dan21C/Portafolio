using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace APX.Infrastructure.Persistence.Seed;

public static class DatabaseInitializer
{
    public static async Task InitializeDatabaseAsync(this IServiceProvider services, CancellationToken cancellationToken = default) => await services.InitializeDatabaseAsync(false, cancellationToken);

    /// <param name="includeDevelopmentData">Solo en Development: agrega datos de ejemplo del módulo de leads.</param>
    public static async Task InitializeDatabaseAsync(this IServiceProvider services, bool includeDevelopmentData, CancellationToken cancellationToken = default)
    {
        await using var scope = services.CreateAsyncScope(); var db = scope.ServiceProvider.GetRequiredService<ApxDbContext>(); var logger = scope.ServiceProvider.GetRequiredService<ILogger<ApxDbContext>>();
        await db.Database.MigrateAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var existingRoles = await db.Roles.Select(x => x.Name).ToListAsync(cancellationToken);
        db.Roles.AddRange(CatalogSeedData.Roles.Where(role => !existingRoles.Contains(role.Name, StringComparer.OrdinalIgnoreCase)));
        if (!await db.ServiceCategories.AnyAsync(cancellationToken)) db.ServiceCategories.AddRange(CatalogSeedData.Categories);
        if (!await db.Tags.AnyAsync(cancellationToken)) db.Tags.AddRange(CatalogSeedData.Tags);
        if (!await db.UseCases.AnyAsync(cancellationToken)) db.UseCases.AddRange(CatalogSeedData.UseCases);
        if (!await db.Modalities.AnyAsync(cancellationToken)) db.Modalities.AddRange(CatalogSeedData.Modalities);
        await db.SaveChangesAsync(cancellationToken);
        if (!await db.Solutions.IgnoreQueryFilters().AnyAsync(cancellationToken)) { db.Solutions.AddRange(CatalogSeedData.Solutions); await db.SaveChangesAsync(cancellationToken); }
        if (includeDevelopmentData) await LeadsDevelopmentSeed.SeedAsync(db, cancellationToken);
        await transaction.CommitAsync(cancellationToken); logger.LogInformation("APX database seed verified.");
    }
}
