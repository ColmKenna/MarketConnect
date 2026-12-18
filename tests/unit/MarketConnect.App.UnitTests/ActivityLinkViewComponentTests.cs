using System.Data.Common;
using System.Security.Claims;
using MarketConnect.App.ViewComponents;
using MarketConnect.Data;
using MarketConnect.Domain;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.ViewComponents;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace MarketConnect.App.UnitTests;

public sealed class ActivityLinkViewComponentTests
{
    [Theory]
    [InlineData("/Activity", "page")]
    [InlineData("/activity", "page")]
    [InlineData("/Discover", null)]
    [InlineData(null, null)]
    public async Task CountsUnseenEntriesAndSetsAriaCurrent(string? pageRoute, string? expectedAriaCurrent)
    {
        var options = new DbContextOptionsBuilder<MarketConnectDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options;
        await using var db = new MarketConnectDbContext(options);

        var owner = new SharingProfile
        {
            Issuer = "https://issuer.test",
            Subject = "member-1",
            ProfileName = "Alice"
        };
        var other = new SharingProfile
        {
            Issuer = "https://issuer.test",
            Subject = "member-2",
            ProfileName = "Bob"
        };
        db.Profiles.AddRange(owner, other);
        db.Set<ActivityEntry>().AddRange(
            new ActivityEntry { OwnerId = owner.Id, Target = ActivityTarget.Warning, TargetId = Guid.NewGuid(), Summary = "Unseen 1", Seen = false },
            new ActivityEntry { OwnerId = owner.Id, Target = ActivityTarget.Warning, TargetId = Guid.NewGuid(), Summary = "Unseen 2", Seen = false },
            new ActivityEntry { OwnerId = owner.Id, Target = ActivityTarget.Warning, TargetId = Guid.NewGuid(), Summary = "Seen", Seen = true },
            new ActivityEntry { OwnerId = other.Id, Target = ActivityTarget.Warning, TargetId = Guid.NewGuid(), Summary = "Other unseen", Seen = false });
        await db.SaveChangesAsync();

        var component = CreateComponent(db, owner.Issuer, owner.Subject, pageRoute, CancellationToken.None);

        var result = Assert.IsType<ViewViewComponentResult>(await component.InvokeAsync());
        var model = Assert.IsType<ActivityLinkModel>(result.ViewData!.Model);
        Assert.Equal(2, model.Unseen);
        Assert.Equal(expectedAriaCurrent, model.AriaCurrent);
    }

    [Fact]
    public async Task PassesRequestAbortedToCountAsync()
    {
        var interceptor = new InspectingConnectionInterceptor();
        var options = new DbContextOptionsBuilder<MarketConnectDbContext>()
            .UseSqlServer("Server=localhost;Database=Dummy;")
            .AddInterceptors(interceptor)
            .Options;
        await using var db = new MarketConnectDbContext(options);

        using var cts = new CancellationTokenSource();
        cts.Cancel();

        var component = CreateComponent(db, "https://issuer.test", "member-1", "/Discover", cts.Token);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => component.InvokeAsync());
    }

    [Fact]
    public async Task ReturnsNullCountOnStorageFailure()
    {
        var interceptor = new FailingConnectionInterceptor(new TimeoutException("Simulated DB timeout"));
        var options = new DbContextOptionsBuilder<MarketConnectDbContext>()
            .UseSqlServer("Server=localhost;Database=Dummy;")
            .AddInterceptors(interceptor)
            .Options;
        await using var db = new MarketConnectDbContext(options);

        var component = CreateComponent(db, "https://issuer.test", "member-1", "/Activity", CancellationToken.None);

        var result = Assert.IsType<ViewViewComponentResult>(await component.InvokeAsync());
        var model = Assert.IsType<ActivityLinkModel>(result.ViewData!.Model);
        Assert.Null(model.Unseen);
        Assert.Equal("page", model.AriaCurrent);
    }

    private static ActivityLinkViewComponent CreateComponent(MarketConnectDbContext db, string issuer, string subject,
        string? pageRoute, CancellationToken requestAborted)
    {
        var user = new ClaimsPrincipal(new ClaimsIdentity(
        [
            new Claim("iss", issuer),
            new Claim("sub", subject)
        ], "test"));
        var httpContext = new DefaultHttpContext
        {
            User = user,
            RequestAborted = requestAborted
        };
        var routeData = new RouteData();
        if (pageRoute != null)
        {
            routeData.Values["page"] = pageRoute;
        }
        return new ActivityLinkViewComponent(db)
        {
            ViewComponentContext = new ViewComponentContext
            {
                ViewContext = new ViewContext
                {
                    HttpContext = httpContext,
                    RouteData = routeData
                }
            }
        };
    }

    private sealed class InspectingConnectionInterceptor : DbConnectionInterceptor
    {
        public override ValueTask<InterceptionResult> ConnectionOpeningAsync(DbConnection connection,
            ConnectionEventData eventData, InterceptionResult result, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return ValueTask.FromResult(result);
        }
    }

    private sealed class FailingConnectionInterceptor(Exception exception) : DbConnectionInterceptor
    {
        public override ValueTask<InterceptionResult> ConnectionOpeningAsync(DbConnection connection,
            ConnectionEventData eventData, InterceptionResult result, CancellationToken cancellationToken = default) =>
            throw exception;
    }
}
