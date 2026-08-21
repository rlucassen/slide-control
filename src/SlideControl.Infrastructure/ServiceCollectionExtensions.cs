using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SlideControl.Core.Persistence;
using SlideControl.Infrastructure.Persistence;

namespace SlideControl.Infrastructure;

public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Registers the SQLite-backed device store. <paramref name="databasePath"/> and
    /// <paramref name="dataProtectionKeysPath"/> both live under the app's single
    /// persisted data volume (see docker-compose.yml's <c>/data</c> mount) so pairing
    /// survives container restarts/redeploys.
    /// </summary>
    public static IServiceCollection AddSlideInfrastructure(this IServiceCollection services, string databasePath, string dataProtectionKeysPath)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(databasePath)!);
        Directory.CreateDirectory(dataProtectionKeysPath);

        services.AddDbContextFactory<SlideDbContext>(options =>
            options.UseSqlite($"Data Source={databasePath}"));

        services.AddDataProtection()
            .PersistKeysToFileSystem(new DirectoryInfo(dataProtectionKeysPath))
            .SetApplicationName("SlideControl");

        services.AddScoped<ISlideDeviceRepository, SlideDeviceRepository>();

        return services;
    }

    /// <summary>Applies any pending EF Core migrations. Call once at startup.</summary>
    public static async Task MigrateSlideDatabaseAsync(this IServiceProvider services)
    {
        await using var scope = services.CreateAsyncScope();
        var dbContextFactory = scope.ServiceProvider.GetRequiredService<IDbContextFactory<SlideDbContext>>();
        await using var db = await dbContextFactory.CreateDbContextAsync();
        await db.Database.MigrateAsync();
    }
}
