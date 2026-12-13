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

public sealed class HomeLensDbContext(DbContextOptions<HomeLensDbContext> options) : DbContext(options)
{
    public DbSet<PluginSetting> PluginSettings => Set<PluginSetting>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        var setting = modelBuilder.Entity<PluginSetting>();
        setting.HasKey(s => new { s.PluginId, s.Name });
        setting.Property(s => s.PluginId).HasMaxLength(100);
        setting.Property(s => s.Name).HasMaxLength(100);
    }
}
