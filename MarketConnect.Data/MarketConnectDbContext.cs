using Microsoft.EntityFrameworkCore;

namespace MarketConnect.Data;

public sealed class MarketConnectDbContext(DbContextOptions<MarketConnectDbContext> options)
    : DbContext(options);
