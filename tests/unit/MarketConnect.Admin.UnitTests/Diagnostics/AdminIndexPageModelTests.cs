using MarketConnect.Admin.Pages.Admin;
using MarketConnect.Admin.Services.Diagnostics;
using Moq;

namespace MarketConnect.Admin.UnitTests.Diagnostics;

public class AdminIndexPageModelTests
{
    private static DiagnosticsSummaryModel AllHealthySummary() => new()
    {
        StoreHealth =
        [
            new StoreHealthStatus { Name = "Identity Store", IsHealthy = true, Detail = "Connected" },
            new StoreHealthStatus { Name = "Configuration Store", IsHealthy = true, Detail = "Connected" },
            new StoreHealthStatus { Name = "Operational Store", IsHealthy = true, Detail = "Connected" }
        ],
        SigningKeyId = "active-key-1",
        ReservedClaimHolderCount = 0
    };

    [Fact]
    public async Task OnGetAsync_CallsGetSummaryAsync_AndNeverCallsGetDiagnosticsAsync()
    {
        var service = new Mock<IDiagnosticsService>(MockBehavior.Strict);
        service.Setup(s => s.GetSummaryAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(AllHealthySummary());

        var page = new IndexModel(service.Object);
        await page.OnGetAsync(CancellationToken.None);

        service.Verify(s => s.GetSummaryAsync(It.IsAny<CancellationToken>()), Times.Once);
        service.Verify(s => s.GetDiagnosticsAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task OnGetAsync_AllHealthy_SetsNoIssuesAndNoBadge()
    {
        var service = new Mock<IDiagnosticsService>();
        service.Setup(s => s.GetSummaryAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(AllHealthySummary());

        var page = new IndexModel(service.Object);
        await page.OnGetAsync(CancellationToken.None);

        Assert.False(page.HasIssues);
        Assert.Empty(page.Issues);

        DashboardCard diagnosticsCard = page.CardGroups
            .SelectMany(g => g.Cards)
            .Single(c => c.Id == "dashboard-card-diagnostics");
        Assert.False(diagnosticsCard.IsWarning);
        Assert.Null(diagnosticsCard.Badge);
    }

    [Fact]
    public async Task OnGetAsync_DegradedStoreMissingKeyAndSingularReservedClaim_FormatsExpectedIssuesAndBadge()
    {
        DiagnosticsSummaryModel summary = AllHealthySummary();
        summary.StoreHealth[1] = new StoreHealthStatus
        {
            Name = "Configuration Store",
            IsHealthy = false,
            Detail = "Unable to connect to the store."
        };
        summary.SigningKeyId = null;
        summary.ReservedClaimHolderCount = 1;

        var service = new Mock<IDiagnosticsService>();
        service.Setup(s => s.GetSummaryAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(summary);

        var page = new IndexModel(service.Object);
        await page.OnGetAsync(CancellationToken.None);

        Assert.True(page.HasIssues);
        Assert.Equal(
        [
            "Configuration Store store is degraded: Unable to connect to the store..",
            "No active signing key is configured.",
            "1 user holding unauthorized reserved claim type."
        ], page.Issues);

        DashboardCard diagnosticsCard = page.CardGroups
            .SelectMany(g => g.Cards)
            .Single(c => c.Id == "dashboard-card-diagnostics");
        Assert.True(diagnosticsCard.IsWarning);
        Assert.Equal(3, diagnosticsCard.Badge);
    }

    [Fact]
    public async Task OnGetAsync_MultipleReservedClaimHolders_FormatsPluralIssueMessage()
    {
        DiagnosticsSummaryModel summary = AllHealthySummary();
        summary.ReservedClaimHolderCount = 3;

        var service = new Mock<IDiagnosticsService>();
        service.Setup(s => s.GetSummaryAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(summary);

        var page = new IndexModel(service.Object);
        await page.OnGetAsync(CancellationToken.None);

        Assert.True(page.HasIssues);
        Assert.Equal(["3 users holding unauthorized reserved claim types."], page.Issues);

        DashboardCard diagnosticsCard = page.CardGroups
            .SelectMany(g => g.Cards)
            .Single(c => c.Id == "dashboard-card-diagnostics");
        Assert.True(diagnosticsCard.IsWarning);
        Assert.Equal(1, diagnosticsCard.Badge);
    }

    [Fact]
    public async Task OnGetAsync_IncludesModeratorsReviewersAndSuspensionsDashboardCards()
    {
        var service = new Mock<IDiagnosticsService>();
        service.Setup(s => s.GetSummaryAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(AllHealthySummary());

        var page = new IndexModel(service.Object);
        await page.OnGetAsync(CancellationToken.None);

        var cards = page.CardGroups.SelectMany(g => g.Cards).ToList();

        Assert.Contains(cards, c => c.Id == "dashboard-card-moderators" && c.Page == "/Admin/Moderators");
        Assert.Contains(cards, c => c.Id == "dashboard-card-reviewers" && c.Page == "/Admin/Reviewers");
        Assert.Contains(cards, c => c.Id == "dashboard-card-suspensions" && c.Page == "/Admin/Suspensions/Index");
    }
}
