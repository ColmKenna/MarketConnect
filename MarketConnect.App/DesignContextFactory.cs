using MarketConnect.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace MarketConnect.App;

public sealed class DesignContextFactory : IDesignTimeDbContextFactory<MarketConnectDbContext>
{
    public MarketConnectDbContext CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<MarketConnectDbContext>()
            .UseSqlServer("Server=(localdb)\\mssqllocaldb;Database=MarketConnect_DesignTime;Trusted_Connection=True")
            .Options);
}
