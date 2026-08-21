using Microsoft.EntityFrameworkCore;

namespace SlideControl.Infrastructure.Persistence;

public sealed class SlideDbContext : DbContext
{
    public SlideDbContext(DbContextOptions<SlideDbContext> options)
        : base(options)
    {
    }

    public DbSet<SlideDeviceEntity> Devices => Set<SlideDeviceEntity>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<SlideDeviceEntity>(entity =>
        {
            entity.ToTable("SlideDevices");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Name).IsRequired().HasMaxLength(200);
            entity.Property(e => e.Host).IsRequired().HasMaxLength(255);
            entity.Property(e => e.EncryptedDeviceCode).IsRequired();
            entity.HasIndex(e => e.Host).IsUnique();
        });
    }
}
