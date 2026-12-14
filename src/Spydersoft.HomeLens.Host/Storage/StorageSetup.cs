using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using Spydersoft.HomeLens.Data;
using Spydersoft.HomeLens.Host.Secrets;

namespace Spydersoft.HomeLens.Host.Storage;

public static class StorageSetup
{
    private const string MasterKeyName = "HOMELENS_MASTER_KEY";

    public static void AddStorage(this IServiceCollection services)
    {
        services.AddDbContextFactory<HomeLensDbContext>((provider, options) =>
        {
            var configuration = provider.GetRequiredService<IConfiguration>();
            var connectionString = configuration["Database:ConnectionString"];
            if (IsSqlite(configuration))
            {
                var file = Path.Combine(DataDirectory(provider), "homelens.db");
                options.UseSqlite(connectionString ?? $"Data Source={file}",
                    b => b.MigrationsAssembly("Spydersoft.HomeLens.Data.Sqlite"));
            }
            else
            {
                options.UseNpgsql(
                    connectionString ?? throw new InvalidOperationException("Postgres needs Database:ConnectionString."),
                    b => b.MigrationsAssembly("Spydersoft.HomeLens.Data.Postgres"));
            }
        });
        services.AddSingleton(provider => new SecretProtector(MasterKey(provider)));
    }

    public static async Task InitializeStorageAsync(this WebApplication app)
    {
        // Fail at startup, not on the first secret.
        app.Services.GetRequiredService<SecretProtector>();

        var contexts = app.Services.GetRequiredService<IDbContextFactory<HomeLensDbContext>>();
        await using var context = await contexts.CreateDbContextAsync();
        await context.Database.MigrateAsync();
    }

    private static bool IsSqlite(IConfiguration configuration) =>
        (configuration["Database:Provider"] ?? "sqlite").ToLowerInvariant() switch
        {
            "sqlite" => true,
            "postgres" => false,
            var other => throw new InvalidOperationException($"Unknown Database:Provider '{other}'.")
        };

    internal static string DataDirectory(IServiceProvider provider)
    {
        var configuration = provider.GetRequiredService<IConfiguration>();
        var environment = provider.GetRequiredService<IHostEnvironment>();
        var directory = Path.GetFullPath(configuration["Data:Directory"] ?? "data", environment.ContentRootPath);
        Directory.CreateDirectory(directory);
        return directory;
    }

    private static byte[] MasterKey(IServiceProvider provider)
    {
        var configuration = provider.GetRequiredService<IConfiguration>();
        if (configuration[MasterKeyName] is { Length: > 0 } value)
            return Decode(value);

        if (!IsSqlite(configuration))
            throw new InvalidOperationException($"Set {MasterKeyName} to 32 random bytes in base64.");

        var file = Path.Combine(DataDirectory(provider), "master.key");
        if (!File.Exists(file))
        {
            var options = new FileStreamOptions { Mode = FileMode.CreateNew, Access = FileAccess.Write };
            if (!OperatingSystem.IsWindows())
                options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
            using var writer = new StreamWriter(file, options);
            writer.Write(Convert.ToBase64String(RandomNumberGenerator.GetBytes(SecretProtector.KeySize)));
        }

        return Decode(File.ReadAllText(file));
    }

    private static byte[] Decode(string value)
    {
        var key = new byte[value.Length];
        return Convert.TryFromBase64String(value.Trim(), key, out var length) && length == SecretProtector.KeySize
            ? key[..length]
            : throw new InvalidOperationException($"{MasterKeyName} must be 32 bytes in base64.");
    }
}
