using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace Spydersoft.HomeLens.Data;

public sealed class PluginSetting
{
    public required string PluginId { get; set; }
    public required string Name { get; set; }

    /// <summary>JSON, encrypted when <see cref="Secret"/> is set.</summary>
    public required string Value { get; set; }

    public bool Secret { get; set; }
}

/// <summary>A paired screen.</summary>
public sealed class Device
{
    public Guid Id { get; set; }
    public required string Name { get; set; }
    public string? Profile { get; set; }
    public required string TokenHash { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime LastSeenAt { get; set; }

    /// <summary>The layout it shows; the default when unset.</summary>
    public Guid? LayoutId { get; set; }

    /// <summary>Whether a person at this screen may act, not only look.</summary>
    public bool CanInteract { get; set; }
}

public sealed class Layout
{
    public Guid Id { get; set; }
    public required string Name { get; set; }

    /// <summary>JSON.</summary>
    public required string Tiles { get; set; }

    public bool IsDefault { get; set; }
}

public sealed class HomeLensDbContext(DbContextOptions<HomeLensDbContext> options)
    : DbContext(options), IDataProtectionKeyContext
{
    public DbSet<PluginSetting> PluginSettings => Set<PluginSetting>();

    public DbSet<Device> Devices => Set<Device>();
    public DbSet<Layout> Layouts => Set<Layout>();
    public DbSet<DataProtectionKey> DataProtectionKeys => Set<DataProtectionKey>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        var setting = modelBuilder.Entity<PluginSetting>();
        setting.HasKey(s => new { s.PluginId, s.Name });
        setting.Property(s => s.PluginId).HasMaxLength(100);
        setting.Property(s => s.Name).HasMaxLength(100);

        var device = modelBuilder.Entity<Device>();
        device.HasIndex(d => d.TokenHash).IsUnique();
        device.Property(d => d.TokenHash).HasMaxLength(64);
        device.Property(d => d.Name).HasMaxLength(60);
        device.Property(d => d.Profile).HasMaxLength(20);

        modelBuilder.Entity<Layout>().Property(l => l.Name).HasMaxLength(60);
    }
}
