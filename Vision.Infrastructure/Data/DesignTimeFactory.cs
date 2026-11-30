using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Vision.Infrastructure.Data;

// Utilise uniquement par dotnet ef (migrations)
public class DesignTimeFactory : IDesignTimeDbContextFactory<VisionDbContext>
{
    public VisionDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<VisionDbContext>()
            .UseSqlite($"Data Source={DatabasePath.Get()}").Options;
        return new VisionDbContext(options);
    }
}
