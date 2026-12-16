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

    /// <summary>The look it wears; dark when unset.</summary>
    public string? Theme { get; set; }

    /// <summary>What moves over it, if anything.</summary>
    public string? Background { get; set; }

    /// <summary>"HH:mm" in the screen's own time, when the background is off.</summary>
    public string? BackgroundOffFrom { get; set; }

    public string? BackgroundOffTo { get; set; }

    /// <summary>Seconds a tablet may sit untouched before it returns to its scheduled page; 0 never, unset 120.</summary>
    public int? IdleSeconds { get; set; }

    /// <summary>Percent its widgets are drawn at; 100 when unset.</summary>
    public int? Scale { get; set; }

    /// <summary>JSON: the layouts it shows in turn; the default ones when empty.</summary>
    public string Pages { get; set; } = "";

    /// <summary>"HH:mm" in the screen's own time, when it dims.</summary>
    public string? NightFrom { get; set; }

    public string? NightTo { get; set; }

    /// <summary>Percent while dimmed; 0 is dark.</summary>
    public int NightBrightness { get; set; }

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

    /// <summary>"HH:mm": shown only between these times, when set.</summary>
    public string? From { get; set; }

    public string? To { get; set; }

    /// <summary>How long it shows when pages take turns.</summary>
    public int PageSeconds { get; set; } = 30;

    /// <summary>How long each widget shows where several share one spot.</summary>
    public int RegionSeconds { get; set; } = 10;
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
