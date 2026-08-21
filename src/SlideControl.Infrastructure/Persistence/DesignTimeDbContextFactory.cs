using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace SlideControl.Infrastructure.Persistence;

/// <summary>
/// Lets `dotnet ef migrations add` construct a <see cref="SlideDbContext"/> without
/// spinning up the full Web host. The connection string here is never actually used
/// to connect — only to satisfy the provider during migration scaffolding.
/// </summary>
public sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<SlideDbContext>
{
    public SlideDbContext CreateDbContext(string[] args)
    {
        var optionsBuilder = new DbContextOptionsBuilder<SlideDbContext>()
            .UseSqlite("Data Source=designtime.db");

        return new SlideDbContext(optionsBuilder.Options);
    }
}
