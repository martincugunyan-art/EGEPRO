using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace EgeUltra.Storage;

public sealed class EgeDbContextFactory : IDesignTimeDbContextFactory<EgeDbContext>
{
    public EgeDbContext CreateDbContext(string[] args)
    {
        var path = args.FirstOrDefault() ?? Path.Combine(AppContext.BaseDirectory, "egepro-design.db");
        var options = new DbContextOptionsBuilder<EgeDbContext>()
            .UseSqlite($"Data Source={path}")
            .Options;
        return new EgeDbContext(options);
    }
}
