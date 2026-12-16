using System.Text.Json;
using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Spydersoft.HomeLens.Data;

namespace Spydersoft.HomeLens.Host.Auth;

/// <summary>Paired screens. Only a hash of each token is stored.</summary>
public sealed class DeviceStore(IDbContextFactory<HomeLensDbContext> contexts, TimeProvider time)
{
    private static readonly TimeSpan SeenResolution = TimeSpan.FromHours(1);

    public async Task<(Device Device, string Token)> AddAsync(string name, string? profile,
        CancellationToken cancellationToken)
    {
        var token = Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(32));
        var now = time.GetUtcNow().UtcDateTime;
        var device = new Device
        {
            Id = Guid.NewGuid(),
            Name = name,
            Profile = profile,
            TokenHash = Hash(token),
            CreatedAt = now,
            LastSeenAt = now
        };

        await using var context = await contexts.CreateDbContextAsync(cancellationToken);
        context.Devices.Add(device);
        await context.SaveChangesAsync(cancellationToken);
        return (device, token);
    }

    public async Task<Device?> FindByTokenAsync(string token, CancellationToken cancellationToken)
    {
        var hash = Hash(token);
        await using var context = await contexts.CreateDbContextAsync(cancellationToken);
        var device = await context.Devices.SingleOrDefaultAsync(d => d.TokenHash == hash, cancellationToken);
        var now = time.GetUtcNow().UtcDateTime;
        if (device is not null && now - device.LastSeenAt > SeenResolution)
        {
            device.LastSeenAt = now;
            await context.SaveChangesAsync(cancellationToken);
        }

        return device;
    }

    public async Task<Device?> FindAsync(Guid id, CancellationToken cancellationToken)
    {
        await using var context = await contexts.CreateDbContextAsync(cancellationToken);
        return await context.Devices.AsNoTracking().SingleOrDefaultAsync(d => d.Id == id, cancellationToken);
    }

    public async Task<List<Device>> ListAsync(CancellationToken cancellationToken)
    {
        await using var context = await contexts.CreateDbContextAsync(cancellationToken);
        return await context.Devices.AsNoTracking().OrderBy(d => d.Name).ToListAsync(cancellationToken);
    }

    public async Task<bool> UpdateAsync(Guid id, DeviceUpdate update, CancellationToken cancellationToken)
    {
        await using var context = await contexts.CreateDbContextAsync(cancellationToken);
        return await context.Devices.Where(d => d.Id == id).ExecuteUpdateAsync(
            d => d.SetProperty(x => x.Name, update.Name)
                .SetProperty(x => x.Profile, update.Profile)
                .SetProperty(x => x.Pages, JsonSerializer.Serialize(update.Pages ?? Array.Empty<Guid>(), JsonSerializerOptions.Default))
                .SetProperty(x => x.Theme, update.Theme)
                .SetProperty(x => x.Background, update.Background)
                .SetProperty(x => x.BackgroundOffFrom, update.BackgroundOffFrom)
                .SetProperty(x => x.BackgroundOffTo, update.BackgroundOffTo)
                .SetProperty(x => x.IdleSeconds, update.IdleSeconds)
                .SetProperty(x => x.Scale, update.Scale)
                .SetProperty(x => x.NightFrom, update.NightFrom)
                .SetProperty(x => x.NightTo, update.NightTo)
                .SetProperty(x => x.NightBrightness, update.NightBrightness)
                .SetProperty(x => x.CanInteract, update.CanInteract),
            cancellationToken) > 0;
    }

    public async Task<bool> RemoveAsync(Guid id, CancellationToken cancellationToken)
    {
        await using var context = await contexts.CreateDbContextAsync(cancellationToken);
        return await context.Devices.Where(d => d.Id == id).ExecuteDeleteAsync(cancellationToken) > 0;
    }

    private static string Hash(string token) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
}
