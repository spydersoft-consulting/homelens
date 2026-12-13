using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Spydersoft.HomeLens.Data.Sqlite;

/// <summary>For <c>dotnet ef migrations</c> only.</summary>
public sealed class DesignTimeFactory : IDesignTimeDbContextFactory<HomeLensDbContext>
{
    public HomeLensDbContext CreateDbContext(string[] args) => new(new DbContextOptionsBuilder<HomeLensDbContext>()
        .UseSqlite("Data Source=design.db", b => b.MigrationsAssembly(typeof(DesignTimeFactory).Assembly.GetName().Name))
        .Options);
}
