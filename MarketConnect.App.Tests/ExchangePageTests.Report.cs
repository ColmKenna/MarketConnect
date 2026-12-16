using System.Net;
using MarketConnect.Domain;
using Microsoft.EntityFrameworkCore;

namespace MarketConnect.App.Tests;

// Reporting the conversation from the exchange page.
public sealed partial class ExchangePageTests
{
    [Fact, Trait("AC", "AC-9")]
    public async Task ReportLinkOnlyForParties()
    {
        var n = await NegotiationAsync();
        var link = $"href=\"/report/conversation/{n.ExchangeId}?back=%2FExchanges%2FDetails%2F{n.ExchangeId}\">Report this conversation</a>";

        foreach (var party in new[] { n.Dara, n.Niamh })
        {
            using var client = site.Client(party.Subject);
            Assert.Contains(link, await client.GetStringAsync($"/Exchanges/Details/{n.ExchangeId}"));
        }
        // An ended exchange can still be reported.
        await using (var db = site.Database.Open())
        {
            var version = await db.Exchanges.Where(e => e.Id == n.ExchangeId).Select(e => e.Version).SingleAsync();
            await Exchanges(db).EndAsync(n.Niamh.Id, n.ExchangeId, version, null, null);
        }
        using var niamh = site.Client(n.Niamh.Subject);
        Assert.Contains(link, await niamh.GetStringAsync($"/Exchanges/Details/{n.ExchangeId}"));
        using var eoin = site.Client(n.Eoin.Subject);
        Assert.Equal(HttpStatusCode.NotFound, (await eoin.GetAsync($"/Exchanges/Details/{n.ExchangeId}")).StatusCode);
    }

    [Fact, Trait("AC", "AC-9")]
    public async Task ReportPageAcceptsConversationKindForParties()
    {
        var n = await NegotiationAsync();
        var path = $"/report/conversation/{n.ExchangeId}?back=%2FExchanges%2FDetails%2F{n.ExchangeId}";
        using var eoin = site.Client(n.Eoin.Subject);
        using var niamh = site.Client(n.Niamh.Subject);

        Assert.Equal(HttpStatusCode.NotFound, (await eoin.GetAsync(path)).StatusCode);
        var form = await PageAsync(niamh, path);
        Assert.Contains("<h1>Report conversation</h1>", form);
        Assert.Contains("<strong>Your conversation with Dara about “Ladder”</strong>", form);

        using var posted = await PostFormAsync(niamh, path, form,
            ("Reason", nameof(ReportReason.HarassmentOrAbuse)), ("Detail", "Calls late at night"));
        Assert.Equal(HttpStatusCode.Redirect, posted.StatusCode);
        Assert.Contains("Report received", await PageAsync(niamh, posted.Headers.Location!.OriginalString));

        await using var db = site.Database.Open();
        var item = await db.ModerationCases.AsNoTracking().Include(c => c.Reports).SingleAsync(c => c.SubjectId == n.ExchangeId);
        Assert.Equal((ReportSubjectKind.Conversation, n.Dara.Id, ModerationCaseState.Open),
            (item.SubjectKind, item.SubjectOwnerId, item.State));
        var report = Assert.Single(item.Reports);
        Assert.Equal((n.Niamh.Id, ReportReason.HarassmentOrAbuse, "Calls late at night"), (report.ReporterProfileId, report.Reason, report.Detail));
    }
}
