using MarketConnect.Data;
using MarketConnect.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;

namespace MarketConnect.App.Tests;

internal static class ReviewCase
{
    public static async Task<HandoverCase> CompleteAsync(RequestSite site, TimeProvider time)
    {
        var c = await HandoverCase.CreateAsync(site, time);
        var e = c.Exchange;
        await using var db = site.Database.Open();
        var workflow = new ExchangeWorkflow(db, time);
        await workflow.ConfirmHandoverAsync(e.SharerId, e.Id, e.Version);
        var pending = await workflow.LoadForPartyAsync(e.SeekerId, e.Id);
        await workflow.ConfirmHandoverAsync(e.SeekerId, e.Id, pending!.Version);
        return c with { Exchange = await db.Exchanges.AsNoTracking().SingleAsync(x => x.Id == e.Id) };
    }
}

[Collection(RequestSiteCollection.Name), Trait("Story", "US-0063")]
public sealed class PrivateReviewTests(RequestSite site)
{
    private readonly FakeTimeProvider time = new(DateTimeOffset.UtcNow);
    private static ReviewInput Input(string text = "Ready at the agreed time") => new() { Overall = 4, Feedback = text };

    [Theory, Trait("AC", "AC-7"), Trait("AC", "AC-10")]
    [InlineData("negotiating")]
    [InlineData("agreed")]
    [InlineData("pending")]
    [InlineData("cancelled")]
    [InlineData("abandoned")]
    [InlineData("closed")]
    [InlineData("item")]
    public async Task DeniesEveryExchangeExceptCompletedProduce(string state)
    {
        var c = await HandoverCase.CreateAsync(site, time, state == "item" ? OfferKind.Item : OfferKind.Produce,
            state is not ("negotiating" or "abandoned"));
        var e = c.Exchange;
        await using var db = site.Database.Open();
        var exchange = new ExchangeWorkflow(db, time);
        switch (state)
        {
            case "pending":
                await exchange.ConfirmHandoverAsync(e.SeekerId, e.Id, e.Version);
                break;
            case "abandoned":
            case "cancelled":
                await exchange.EndAsync(e.SharerId, e.Id, e.Version, ExchangeEndReason.PlansChanged, null);
                break;
            case "closed":
                await db.Profiles.Where(p => p.Id == e.SeekerId).ExecuteUpdateAsync(s => s.SetProperty(p => p.Suspended, true));
                await exchange.SweepAsync();
                break;
            case "item":
                // A future completed loan must not enter the produce review flow.
                await db.Exchanges.Where(x => x.Id == e.Id).ExecuteUpdateAsync(s => s
                    .SetProperty(x => x.State, ExchangeState.Completed).SetProperty(x => x.EndedAt, time.GetUtcNow()));
                break;
        }
        var reviews = new ReviewWorkflow(db, time, NullLogger<ReviewWorkflow>.Instance);
        Assert.Null(await reviews.LoadAsync(e.SharerId, e.Id));
        Assert.Equal(ReviewOutcome.NotFound, await reviews.SaveAsync(e.SharerId, e.Id, null, Input()));
        Assert.False(await db.SharingReviews.AnyAsync(r => r.ExchangeId == e.Id));
    }

    [Fact, Trait("AC", "AC-8"), Trait("AC", "AC-10"), Trait("AC", "AC-11")]
    public async Task EachAuthorSeesOnlyTheirOwnVersionAndCannotOverwriteFromAnotherTab()
    {
        var e = (await ReviewCase.CompleteAsync(site, time)).Exchange;
        await using var db = site.Database.Open();
        var reviews = new ReviewWorkflow(db, time, NullLogger<ReviewWorkflow>.Instance);
        var input = new ReviewInput { Overall = 5, Communication = 1, Punctuality = 2, Respect = 3,
            Accuracy = 4, Quality = 5, Feedback = "  Excellent apples  " };
        Assert.Equal(ReviewOutcome.Saved, await reviews.SaveAsync(e.SeekerId, e.Id, null, input));
        var first = (await reviews.LoadAsync(e.SeekerId, e.Id))!.Own!;
        Assert.Equal(e.SharerId, first.RecipientId);
        Assert.Equal("Excellent apples", first.Feedback);
        Assert.Equal((5, 1, 2, 3, 4, 5), (first.Overall, first.Communication, first.Punctuality,
            first.Respect, first.Accuracy, first.Quality));
        Assert.Null((await reviews.LoadAsync(e.SharerId, e.Id))!.Own);
        Assert.Equal(ReviewOutcome.Conflict, await reviews.SaveAsync(e.SharerId, e.Id, first.Version, Input()));
        Assert.Equal(ReviewOutcome.Saved, await reviews.SaveAsync(e.SharerId, e.Id, null, Input()));
        Assert.Equal(ReviewOutcome.Saved, await reviews.SaveAsync(e.SeekerId, e.Id, first.Version, Input("Corrected")));
        Assert.Equal(ReviewOutcome.Conflict, await reviews.SaveAsync(e.SeekerId, e.Id, first.Version, Input("Stale")));
        var saved = (await reviews.LoadAsync(e.SeekerId, e.Id))!.Own!;
        Assert.Equal("Corrected", saved.Feedback);
        Assert.Null(saved.Quality);
        Assert.NotEqual(first.Version, saved.Version);
        Assert.Equal(2, await db.SharingReviews.CountAsync(r => r.ExchangeId == e.Id));
    }

    [Theory, Trait("AC", "AC-9"), Trait("AC", "AC-8")]
    [InlineData(null, 5, null, false)]
    [InlineData(0, null, null, false)]
    [InlineData(6, null, null, false)]
    [InlineData(1, 0, null, false)]
    [InlineData(1, 6, null, false)]
    [InlineData(1, null, 2, false)]
    [InlineData(1, null, null, true)]
    [InlineData(5, 5, null, true)]
    public async Task ValidatesOverallOptionalScoresAndRoleOnTheServer(int? overall, int? respect, int? quality, bool valid)
    {
        var e = (await ReviewCase.CompleteAsync(site, time)).Exchange;
        await using var db = site.Database.Open();
        var reviews = new ReviewWorkflow(db, time, NullLogger<ReviewWorkflow>.Instance);
        var input = new ReviewInput { Overall = overall, Respect = respect, Quality = quality, Feedback = new string('a', 500) };
        Assert.Equal(valid ? ReviewOutcome.Saved : ReviewOutcome.Invalid, await reviews.SaveAsync(e.SharerId, e.Id, null, input));
        Assert.Equal(valid, await db.SharingReviews.AnyAsync(r => r.ExchangeId == e.Id));
    }

    [Fact, Trait("AC", "AC-10")]
    public async Task ConcurrentCreatesKeepOneReviewAndDatabaseRejectsDuplicateKey()
    {
        var e = (await ReviewCase.CompleteAsync(site, time)).Exchange;
        await using var a = site.Database.Open();
        await using var b = site.Database.Open();
        var results = await Task.WhenAll(new ReviewWorkflow(a, time, NullLogger<ReviewWorkflow>.Instance).SaveAsync(e.SharerId, e.Id, null, Input("First")),
            new ReviewWorkflow(b, time, NullLogger<ReviewWorkflow>.Instance).SaveAsync(e.SharerId, e.Id, null, Input("Second")));
        Assert.Contains(ReviewOutcome.Saved, results);
        Assert.Contains(ReviewOutcome.Conflict, results);
        await using var check = site.Database.Open();
        var row = await check.SharingReviews.AsNoTracking().SingleAsync(r => r.ExchangeId == e.Id);
        Assert.Equal(results[0] == ReviewOutcome.Saved ? "First" : "Second", row.Feedback);
        check.Add(row);
        await Assert.ThrowsAsync<DbUpdateException>(() => check.SaveChangesAsync());
    }

    [Fact, Trait("AC", "AC-10"), Trait("AC", "AC-11")]
    public async Task DeadlineIsExclusiveForCreationOnly()
    {
        var e = (await ReviewCase.CompleteAsync(site, time)).Exchange;
        await using var db = site.Database.Open();
        var reviews = new ReviewWorkflow(db, time, NullLogger<ReviewWorkflow>.Instance);
        time.Advance(TimeSpan.FromDays(14) - TimeSpan.FromTicks(1));
        Assert.Equal(ReviewOutcome.Saved, await reviews.SaveAsync(e.SeekerId, e.Id, null, Input("A")));
        var own = (await reviews.LoadAsync(e.SeekerId, e.Id))!.Own!;
        time.Advance(TimeSpan.FromTicks(1));
        Assert.Equal(ReviewOutcome.Closed, await reviews.SaveAsync(e.SharerId, e.Id, null, Input()));
        time.Advance(TimeSpan.FromDays(1));
        Assert.Equal(ReviewOutcome.Closed, await reviews.SaveAsync(e.SharerId, e.Id, null, Input()));
        Assert.Equal(ReviewOutcome.Saved, await reviews.SaveAsync(e.SeekerId, e.Id, own.Version, Input("Edited")));
        Assert.Equal("Edited", (await reviews.LoadAsync(e.SeekerId, e.Id))!.Own!.Feedback);
    }
}
