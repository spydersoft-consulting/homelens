using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Spydersoft.HomeLens.Data.Postgres;

/// <summary>For <c>dotnet ef migrations</c> only.</summary>
public sealed class DesignTimeFactory : IDesignTimeDbContextFactory<HomeLensDbContext>
{
    public HomeLensDbContext CreateDbContext(string[] args) => new(new DbContextOptionsBuilder<HomeLensDbContext>()
        .UseNpgsql("Host=localhost;Database=homelens", b => b.MigrationsAssembly(typeof(DesignTimeFactory).Assembly.GetName().Name))
        .Options);
}
