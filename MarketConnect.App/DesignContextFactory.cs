using MarketConnect.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace MarketConnect.App;

public sealed class DesignContextFactory : IDesignTimeDbContextFactory<MarketConnectDbContext>
{
    public MarketConnectDbContext CreateDbContext(string[] args)
    {
        var configuration = new ConfigurationBuilder()
            .AddEnvironmentVariables()
            .AddCommandLine(args)
            .Build();
        // Offline migration generation needs a provider, but must never assume a database.
        var options = new DbContextOptionsBuilder<MarketConnectDbContext>()
            .UseSqlServer(configuration.GetConnectionString("MarketConnectDb"));
        return new MarketConnectDbContext(options.Options);
    }
}
