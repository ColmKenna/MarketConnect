using System.Net;
using MarketConnect.Data;
using MarketConnect.Domain;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging.Abstractions;
using ExchangeDetailsModel = MarketConnect.App.Pages.Exchanges.DetailsModel;
using ExchangeAction = MarketConnect.App.Pages.Exchanges.ExchangeAction;

namespace MarketConnect.App.Tests;

// Ending an exchange from its page (T-3).
public sealed partial class ExchangePageTests
{
    private static string EndSection(string html) => Between(html, "<section id=\"end\"", "</section>");

    [Fact, Trait("AC", "AC-5")]
    public async Task EndControlUsesConfirmStepAndLabelsByState()
    {
        var n = await NegotiationAsync();
        using var niamh = site.Client(n.Niamh.Subject);
        using var dara = site.Client(n.Dara.Subject);
        var path = $"/Exchanges/Details/{n.ExchangeId}";

        var closed = EndSection(await PageAsync(niamh, path));
        Assert.Contains($"href=\"{path}?confirmEnd=true#end\">Abandon negotiation</a>", closed);
        Assert.DoesNotContain("handler=End", closed);

        var confirm = await PageAsync(niamh, $"{path}?confirmEnd=true");
        var abandon = EndSection(confirm);
        Assert.Contains("Abandon this negotiation?", abandon);
        Assert.Contains("Dara will be told. Ladder is released", abandon);
        Assert.Contains("<legend>Reason (optional)</legend>", abandon);
        Assert.DoesNotContain("required=\"required\"", abandon);
        Assert.Contains("<button type=\"submit\">Abandon negotiation</button>", abandon);
        Assert.Contains($"<a href=\"{path}\">Keep the exchange</a>", abandon);

        // Terms agreed while Niamh was confirming: her abandon is refused, and the control now cancels.
        await AgreeAsync(n, new TermsInput(n.From, n.Until, null, null));
        var stale = await PostFormAsync(niamh, $"{path}?handler=End", confirm, ("Version", VersionField().Match(confirm).Groups[1].Value));
        Assert.Equal(path, stale.Headers.Location!.OriginalString);
        var agreed = await PageAsync(niamh, path);
        Assert.Contains("The exchange changed. Check it before ending it.", agreed);
        Assert.Contains($"href=\"{path}?confirmEnd=true#end\">Cancel exchange</a>", EndSection(agreed));

        var cancelConfirm = await PageAsync(niamh, $"{path}?confirmEnd=true");
        var cancel = EndSection(cancelConfirm);
        Assert.Contains("Cancel this exchange?", cancel);
        Assert.Contains("Dara will be told, with your reason.", cancel);
        Assert.Contains("<legend>Reason <span class=\"required\" aria-hidden=\"true\">*</span></legend>", cancel);
        Assert.Equal(Enum.GetValues<ExchangeEndReason>().Length, cancel.Split("required=\"required\"").Length - 1);
        Assert.Contains("Couldn't agree on arrangements", cancel);

        var noReason = await PostFormAsync(niamh, $"{path}?handler=End", cancelConfirm,
            ("Version", VersionField().Match(cancelConfirm).Groups[1].Value), ("EndDetail", "Job postponed"));
        Assert.Equal(HttpStatusCode.OK, noReason.StatusCode);
        var refused = EndSection(WebUtility.HtmlDecode(await noReason.Content.ReadAsStringAsync()));
        Assert.Contains("Choose a reason for cancelling.", refused);
        Assert.Contains("Job postponed</textarea>", refused);

        var cancelled = await PostFormAsync(niamh, $"{path}?handler=End", cancelConfirm,
            ("Version", VersionField().Match(cancelConfirm).Groups[1].Value), ("EndReason", "PlansChanged"), ("EndDetail", "Job postponed"));
        Assert.Contains("Exchange ended.", await PageAsync(niamh, cancelled.Headers.Location!.OriginalString));

        // Dara reads the reason and the detail on the exchange.
        var sharerView = await PageAsync(dara, path);
        Assert.Contains("<strong>Cancelled</strong>", sharerView);
        var ended = Between(sharerView, "<section aria-labelledby=\"ended-heading\"", "</section>");
        Assert.Contains("Niamh cancelled the exchange: Plans changed · ", ended);
        Assert.Contains("<blockquote>Job postponed</blockquote>", ended);
        Assert.Contains("<em>Niamh cancelled the exchange: Plans changed</em>", sharerView);
    }

    [Fact, Trait("AC", "AC-7")]
    public async Task EndedExchangeIsReadOnlyWithoutReviewOption()
    {
        var n = await NegotiationAsync();
        await ProposeAsync(n, n.Dara, new TermsInput(n.From, n.Until, null, null));
        using var niamh = site.Client(n.Niamh.Subject);
        using var dara = site.Client(n.Dara.Subject);
        var path = $"/Exchanges/Details/{n.ExchangeId}";
        var confirm = await niamh.GetStringAsync($"{path}?confirmEnd=true");

        await PostFormAsync(niamh, $"{path}?handler=End", confirm, ("Version", VersionField().Match(confirm).Groups[1].Value));

        foreach (var client in new[] { niamh, dara })
        {
            var page = await PageAsync(client, $"{path}?confirmEnd=true&proposeOpen=true");
            Assert.Contains("<strong>Abandoned</strong>", page);
            Assert.Contains("Niamh ended the negotiation · ", page);
            Assert.Contains("No review can be left for an exchange that didn't happen.", page);
            Assert.DoesNotContain("<form method=\"post\" action=\"/Exchanges", page);
            Assert.DoesNotContain("<section id=\"end\"", page);
            Assert.DoesNotContain("Leave a review", page);
            Assert.DoesNotContain("href=\"/Review", page);
            // The pending proposal went with the exchange, without a separate "withdrew" line.
            Assert.DoesNotContain("withdrew", page);
            Assert.DoesNotContain("<h3>Proposed terms</h3>", page);
        }
        Assert.DoesNotContain("Held for an exchange", await PageAsync(dara, "/Listings/Mine"));
    }

    [Fact, Trait("AC", "AC-12")]
    public async Task ClosedExchangeIsReadOnlyAndGivesNoReason()
    {
        var n = await NegotiationAsync();
        await using (var db = site.Database.Open())
        {
            await db.Profiles.Where(p => p.Id == n.Dara.Id).ExecuteUpdateAsync(set => set.SetProperty(p => p.Suspended, true));
            await Exchanges(db).CloseForMemberAsync(n.Dara.Id);
        }
        using var niamh = site.Client(n.Niamh.Subject);

        var page = await PageAsync(niamh, $"/Exchanges/Details/{n.ExchangeId}");

        Assert.Contains("<strong>No longer active</strong>", page);
        Assert.Contains("The exchange is no longer active · ", page);
        Assert.Contains("<em>The exchange is no longer active</em>", page);
        Assert.DoesNotContain("<form method=\"post\" action=\"/Exchanges", page);
        Assert.DoesNotMatch("(?i)suspen|moderat|removed", Between(page, "<main>", "</main>"));
    }

    private sealed class FailExchangeEnd : SaveChangesInterceptor
    {
        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData,
            InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            if (eventData.Context!.ChangeTracker.Entries<Exchange>().Any(e => e.State == EntityState.Modified))
                throw new DbUpdateException("Injected failure");
            return base.SavingChangesAsync(eventData, result, cancellationToken);
        }
    }

    [Fact, Trait("AC", "AC-13")]
    public async Task CancelShowsRetryAndKeepsReasonWhenStorageFails()
    {
        var n = await NegotiationAsync();
        await AgreeAsync(n, new TermsInput(n.From, n.Until, null, null));
        await using var db = site.Database.Open();
        var before = await db.Exchanges.AsNoTracking().SingleAsync(e => e.Id == n.ExchangeId);
        var alertsBefore = await db.Set<ActivityEntry>().CountAsync(a => a.OwnerId == n.Dara.Id);
        var options = new DbContextOptionsBuilder<MarketConnectDbContext>(site.Database.Options())
            .AddInterceptors(new FailExchangeEnd()).Options;
        await using var failing = new MarketConnectDbContext(options);
        var page = new ExchangeDetailsModel(new SharingProfiles(failing), Exchanges(failing),
            NullLogger<ExchangeDetailsModel>.Instance)
        {
            PageContext = MemberContext(n.Niamh.Subject),
            Version = before.Version,
            EndReason = ExchangeEndReason.PlansChanged,
            EndDetail = "Job postponed"
        };

        Assert.IsType<PageResult>(await page.OnPostEndAsync(n.ExchangeId, CancellationToken.None));

        Assert.Equal(StatusCodes.Status503ServiceUnavailable, page.Response.StatusCode);
        Assert.Equal(ExchangeAction.End, page.FailedAction);
        Assert.True(page.ConfirmEnd);
        Assert.True(page.Cancelling);
        Assert.Equal((ExchangeEndReason?)ExchangeEndReason.PlansChanged, page.EndReason);
        Assert.Equal("Job postponed", page.EndDetail);
        Assert.Equivalent(before, await db.Exchanges.AsNoTracking().SingleAsync(e => e.Id == n.ExchangeId), strict: true);
        Assert.Equal(alertsBefore, await db.Set<ActivityEntry>().CountAsync(a => a.OwnerId == n.Dara.Id));
    }
}
