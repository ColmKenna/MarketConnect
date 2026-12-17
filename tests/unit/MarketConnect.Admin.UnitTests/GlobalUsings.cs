global using MarketConnect.Admin.Services;
using MarketConnect.Admin.Configuration;
using Microsoft.Extensions.Options;

namespace MarketConnect.Admin.Tests.Infrastructure;

public static class TestOptions
{
    public const int PageSize = 10;

    public static IOptions<AdminConsoleOptions> AdminConsole { get; } =
        Options.Create(new AdminConsoleOptions
        {
            DefaultPageSize = PageSize
        });
}