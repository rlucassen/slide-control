using Microsoft.AspNetCore.DataProtection;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using SlideControl.Core.Models;
using SlideControl.Infrastructure.Persistence;

namespace SlideControl.Tests;

/// <summary>
/// Round-trips <see cref="SlideDeviceRepository"/> against an in-memory SQLite
/// database, proving persistence works and that <see cref="SlideDevice.DeviceCode"/>
/// is actually encrypted at rest (not just in transit) rather than trusting that by
/// inspection.
/// </summary>
public sealed class SlideDeviceRepositoryTests : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly DbContextOptions<SlideDbContext> _options;
    private readonly SlideDeviceRepository _repository;

    public SlideDeviceRepositoryTests()
    {
        // A single open in-memory connection is required - each new connection to
        // ":memory:" would otherwise be its own empty database.
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();

        _options = new DbContextOptionsBuilder<SlideDbContext>().UseSqlite(_connection).Options;

        using (var db = new SlideDbContext(_options))
        {
            db.Database.EnsureCreated();
        }

        _repository = new SlideDeviceRepository(new TestDbContextFactory(_options), new EphemeralDataProtectionProvider());
    }

    [Fact]
    public async Task AddThenGetById_RoundTripsAllFields()
    {
        var device = NewDevice(name: "Living room", host: "192.168.1.50", code: "AbCd1234");

        await _repository.AddAsync(device);
        var loaded = await _repository.GetByIdAsync(device.Id);

        Assert.NotNull(loaded);
        Assert.Equal(device.Name, loaded!.Name);
        Assert.Equal(device.Host, loaded.Host);
        Assert.Equal(device.DeviceCode, loaded.DeviceCode);
        Assert.Equal(device.MacAddress, loaded.MacAddress);
    }

    [Fact]
    public async Task DeviceCode_IsEncryptedAtRest()
    {
        var device = NewDevice(name: "Bedroom", host: "192.168.1.51", code: "PlainTextCode1");
        await _repository.AddAsync(device);

        await using var db = new SlideDbContext(_options);
        var entity = await db.Devices.SingleAsync(e => e.Id == device.Id);

        Assert.DoesNotContain("PlainTextCode1", entity.EncryptedDeviceCode);
        Assert.NotEqual(device.DeviceCode, entity.EncryptedDeviceCode);
    }

    [Fact]
    public async Task ExistsByHost_ReflectsAddAndDelete()
    {
        var device = NewDevice(name: "Kitchen", host: "192.168.1.52", code: "Code0001");

        Assert.False(await _repository.ExistsByHostAsync(device.Host));

        await _repository.AddAsync(device);
        Assert.True(await _repository.ExistsByHostAsync(device.Host));

        await _repository.DeleteAsync(device.Id);
        Assert.False(await _repository.ExistsByHostAsync(device.Host));
    }

    [Fact]
    public async Task UpdateAsync_PersistsChangesAndReencryptsCode()
    {
        var device = NewDevice(name: "Office", host: "192.168.1.53", code: "OldCode1");
        await _repository.AddAsync(device);

        device.Name = "Office (renamed)";
        device.DeviceCode = "NewCode2";
        device.LastKnownPosition = 0.33;
        await _repository.UpdateAsync(device);

        var loaded = await _repository.GetByIdAsync(device.Id);
        Assert.Equal("Office (renamed)", loaded!.Name);
        Assert.Equal("NewCode2", loaded.DeviceCode);
        Assert.Equal(0.33, loaded.LastKnownPosition);
    }

    [Fact]
    public async Task GetAllAsync_OrdersByName()
    {
        await _repository.AddAsync(NewDevice("Zebra room", "192.168.1.60", "Code0001"));
        await _repository.AddAsync(NewDevice("Anteroom", "192.168.1.61", "Code0002"));

        var all = await _repository.GetAllAsync();

        Assert.Equal(["Anteroom", "Zebra room"], all.Select(d => d.Name));
    }

    [Fact]
    public async Task AddingTwoDevicesWithSameHost_Throws()
    {
        await _repository.AddAsync(NewDevice("First", "192.168.1.70", "Code0001"));

        await Assert.ThrowsAsync<DbUpdateException>(() =>
            _repository.AddAsync(NewDevice("Second", "192.168.1.70", "Code0002")));
    }

    private static SlideDevice NewDevice(string name, string host, string code) => new()
    {
        Name = name,
        Host = host,
        DeviceCode = code,
        MacAddress = "AA:BB:CC:DD:EE:FF",
    };

    public void Dispose() => _connection.Dispose();

    private sealed class TestDbContextFactory(DbContextOptions<SlideDbContext> options) : IDbContextFactory<SlideDbContext>
    {
        public SlideDbContext CreateDbContext() => new(options);

        public Task<SlideDbContext> CreateDbContextAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(CreateDbContext());
    }
}
