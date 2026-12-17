using MarketConnect.Data;
using MarketConnect.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;

namespace MarketConnect.App.Tests;

[Collection(RequestSiteCollection.Name), Trait("Story", "US-0063")]
public sealed class ReviewPublicationTests(RequestSite site)
{
    private static ReviewInput Input(string text = "Great exchange", int overall = 5) =>
        new() { Overall = overall, Feedback = text };

    [Fact, Trait("AC", "AC-11"), Trait("AC", "AC-12")]
    public async Task SecondSubmissionPublishesBothAtomicallyAndPreservesPublicationTimeOnEdit()
    {
        var time = new FakeTimeProvider(new DateTimeOffset(2026, 12, 1, 10, 0, 0, TimeSpan.Zero));
        var e = (await ReviewCase.CompleteAsync(site, time)).Exchange;
        await using var db = site.Database.Open();
        var reviews = new ReviewWorkflow(db, time, NullLogger<ReviewWorkflow>.Instance);

        time.Advance(TimeSpan.FromDays(3));
        Assert.Equal(ReviewOutcome.Saved, await reviews.SaveAsync(e.SharerId, e.Id, null, Input("Sarah first", 4)));
        var sarahPrivate = (await reviews.LoadAsync(e.SharerId, e.Id))!.Own!;
        Assert.Null(sarahPrivate.PublishedAt);
        Assert.Null(sarahPrivate.EditedAt);

        time.Advance(TimeSpan.FromDays(1));
        Assert.Equal(ReviewOutcome.Saved, await reviews.SaveAsync(e.SharerId, e.Id, sarahPrivate.Version, Input("Sarah edited privately", 5)));
        var sarahUpdated = (await reviews.LoadAsync(e.SharerId, e.Id))!.Own!;
        Assert.Null(sarahUpdated.PublishedAt);
        Assert.Null(sarahUpdated.EditedAt);

        time.Advance(TimeSpan.FromDays(1));
        var publishInstant = time.GetUtcNow();
        Assert.Equal(ReviewOutcome.Saved, await reviews.SaveAsync(e.SeekerId, e.Id, null, Input("James second", 5)));

        var rows = await db.SharingReviews.AsNoTracking().Where(r => r.ExchangeId == e.Id).ToListAsync();
        Assert.Equal(2, rows.Count);
        Assert.All(rows, r => Assert.Equal(publishInstant, r.PublishedAt));
        var exchange = await db.Exchanges.AsNoTracking().SingleAsync(x => x.Id == e.Id);
        Assert.Equal(publishInstant, exchange.ReviewsReleasedAt);

        // Editing after publication keeps the original PublishedAt and records EditedAt.
        time.Advance(TimeSpan.FromDays(2));
        var editInstant = time.GetUtcNow();
        var sarahPublished = (await reviews.LoadAsync(e.SharerId, e.Id))!.Own!;
        Assert.Equal(ReviewOutcome.Saved, await reviews.SaveAsync(e.SharerId, e.Id, sarahPublished.Version, Input("Sarah edited after publish", 4)));
        var afterEdit = (await reviews.LoadAsync(e.SharerId, e.Id))!.Own!;
        Assert.Equal(publishInstant, afterEdit.PublishedAt);
        Assert.Equal(editInstant, afterEdit.EditedAt);
    }

    [Fact, Trait("AC", "AC-12")]
    public async Task ConcurrentSubmissionsFromBothPartiesPublishBothWithoutDuplicates()
    {
        var time = new FakeTimeProvider(new DateTimeOffset(2026, 12, 1, 10, 0, 0, TimeSpan.Zero));
        var e = (await ReviewCase.CompleteAsync(site, time)).Exchange;
        await using var a = site.Database.Open();
        await using var b = site.Database.Open();

        var results = await Task.WhenAll(
            new ReviewWorkflow(a, time, NullLogger<ReviewWorkflow>.Instance).SaveAsync(e.SharerId, e.Id, null, Input("From sharer")),
            new ReviewWorkflow(b, time, NullLogger<ReviewWorkflow>.Instance).SaveAsync(e.SeekerId, e.Id, null, Input("From seeker")));

        Assert.All(results, r => Assert.Equal(ReviewOutcome.Saved, r));
        await using var check = site.Database.Open();
        var rows = await check.SharingReviews.AsNoTracking().Where(r => r.ExchangeId == e.Id).ToListAsync();
        Assert.Equal(2, rows.Count);
        Assert.All(rows, r => Assert.NotNull(r.PublishedAt));
        Assert.Equal(rows[0].PublishedAt, rows[1].PublishedAt);
    }

    [Fact, Trait("AC", "AC-13")]
    public async Task Day12SweepRemindsOnlyEligibleNonSubmittersOnceAndSkipsExpiredWindows()
    {
        var start = new DateTimeOffset(2026, 12, 1, 10, 0, 0, TimeSpan.Zero);
        var time = new FakeTimeProvider(start);
        var c = await ReviewCase.CompleteAsync(site, time);
        var e = c.Exchange;
        var expiredCase = await ReviewCase.CompleteAsync(site, time);

        await using var db = site.Database.Open();
        var reviews = new ReviewWorkflow(db, time, NullLogger<ReviewWorkflow>.Instance);

        // Sarah submits early; James does not.
        Assert.Equal(ReviewOutcome.Saved, await reviews.SaveAsync(e.SharerId, e.Id, null, Input("Early review")));

        // 1 second before day 12: no reminders.
        time.SetUtcNow(start.AddDays(12).AddSeconds(-1));
        await reviews.SweepAsync();
        Assert.Empty(await db.Set<ActivityEntry>().AsNoTracking()
            .Where(a => a.Target == ActivityTarget.Exchange && a.TargetId == e.Id && a.Summary!.Contains("48 hours"))
            .ToListAsync());

        // Exactly at day 12, run twice: James receives exactly one reminder; Sarah receives none.
        time.SetUtcNow(start.AddDays(12));
        await reviews.SweepAsync();
        await reviews.SweepAsync();

        var reminders = await db.Set<ActivityEntry>().AsNoTracking()
            .Where(a => a.Target == ActivityTarget.Exchange && a.TargetId == e.Id && a.Summary!.Contains("48 hours"))
            .ToListAsync();
        var only = Assert.Single(reminders);
        Assert.Equal(e.SeekerId, only.OwnerId);

        // Create a fresh completed exchange and jump straight past the 14-day deadline: no expired reminder sent.
        var lateStart = new DateTimeOffset(2026, 12, 1, 10, 0, 0, TimeSpan.Zero);
        var lateTime = new FakeTimeProvider(lateStart);
        var late = (await ReviewCase.CompleteAsync(site, lateTime)).Exchange;
        lateTime.SetUtcNow(lateStart.AddDays(14));
        await new ReviewWorkflow(db, lateTime, NullLogger<ReviewWorkflow>.Instance).SweepAsync();

        Assert.Empty(await db.Set<ActivityEntry>().AsNoTracking()
            .Where(a => a.Target == ActivityTarget.Exchange && a.TargetId == late.Id && a.Summary!.Contains("48 hours"))
            .ToListAsync());
        Assert.NotNull((await db.Exchanges.AsNoTracking().SingleAsync(x => x.Id == expiredCase.Exchange.Id)).ReviewReminderAt);
    }

    [Theory, Trait("AC", "AC-13")]
    [InlineData(25 * 60, "25 hours left")]
    [InlineData(90, "1 hour left")]
    [InlineData(30, "Less than an hour left")]
    public async Task LateReminderStatesTheTimeActuallyLeft(int minutesBeforeDeadline, string expected)
    {
        var start = new DateTimeOffset(2026, 12, 1, 10, 0, 0, TimeSpan.Zero);
        var time = new FakeTimeProvider(start);
        var e = (await ReviewCase.CompleteAsync(site, time)).Exchange;

        // The clock was down from day 12, so the first sweep runs close to the deadline.
        time.SetUtcNow(start + ExchangeRules.ReviewWindow - TimeSpan.FromMinutes(minutesBeforeDeadline));
        await using var db = site.Database.Open();
        await new ReviewWorkflow(db, time, NullLogger<ReviewWorkflow>.Instance).SweepAsync();

        var reminders = await db.Set<ActivityEntry>().AsNoTracking()
            .Where(a => a.Target == ActivityTarget.Exchange && a.TargetId == e.Id && a.Summary!.Contains("to review your exchange"))
            .Select(a => a.Summary)
            .ToListAsync();
        Assert.Equal(2, reminders.Count);
        Assert.All(reminders, summary => Assert.StartsWith($"{expected} to review your exchange", summary));
    }

    [Fact, Trait("AC", "AC-14")]
    public async Task DeadlineSweepReleasesLoneReviewOnceAndRefusesLateSubmissionsEvenBeforeSweep()
    {
        var start = new DateTimeOffset(2026, 12, 1, 10, 0, 0, TimeSpan.Zero);
        var time = new FakeTimeProvider(start);
        var lone = (await ReviewCase.CompleteAsync(site, time)).Exchange;
        var empty = (await ReviewCase.CompleteAsync(site, time)).Exchange;

        await using var db = site.Database.Open();
        var reviews = new ReviewWorkflow(db, time, NullLogger<ReviewWorkflow>.Instance);
        Assert.Equal(ReviewOutcome.Saved, await reviews.SaveAsync(lone.SharerId, lone.Id, null, Input("Lone review")));

        // Before deadline: sweep keeps lone review private.
        time.SetUtcNow(start.AddDays(14).AddTicks(-1));
        await reviews.SweepAsync();
        Assert.Null((await db.SharingReviews.AsNoTracking().SingleAsync(r => r.ExchangeId == lone.Id)).PublishedAt);

        // Exactly at deadline, before sweep runs: late new submission is still closed.
        var cutoff = start.AddDays(14);
        time.SetUtcNow(cutoff);
        Assert.Equal(ReviewOutcome.Closed, await reviews.SaveAsync(lone.SeekerId, lone.Id, null, Input("Too late")));

        // Sweep publishes the lone review once and closes the zero-review exchange.
        await reviews.SweepAsync();
        var firstPublished = (await db.SharingReviews.AsNoTracking().SingleAsync(r => r.ExchangeId == lone.Id)).PublishedAt;
        Assert.Equal(cutoff, firstPublished);
        Assert.Equal(cutoff, (await db.Exchanges.AsNoTracking().SingleAsync(x => x.Id == empty.Id)).ReviewsReleasedAt);
        Assert.False(await db.SharingReviews.AsNoTracking().AnyAsync(r => r.ExchangeId == empty.Id));

        // Repeated sweep later does not alter the original PublishedAt.
        time.Advance(TimeSpan.FromHours(2));
        await reviews.SweepAsync();
        Assert.Equal(cutoff, (await db.SharingReviews.AsNoTracking().SingleAsync(r => r.ExchangeId == lone.Id)).PublishedAt);
    }

    private sealed class FailFirstRelease : SaveChangesInterceptor
    {
        private bool failed;
        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData,
            InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            if (!failed && eventData.Context!.ChangeTracker.Entries<Exchange>().Any(e => e.Entity.ReviewsReleasedAt != null))
            {
                failed = true;
                throw new DbUpdateException("Injected sweep release failure");
            }
            return base.SavingChangesAsync(eventData, result, cancellationToken);
        }
    }

    [Fact, Trait("AC", "AC-14")]
    public async Task FailedReleaseDoesNotStarveLaterExchangesAndRetriesSafely()
    {
        var start = new DateTimeOffset(2026, 12, 1, 10, 0, 0, TimeSpan.Zero);
        var time = new FakeTimeProvider(start);
        var first = (await ReviewCase.CompleteAsync(site, time)).Exchange;
        time.Advance(TimeSpan.FromMinutes(1));
        var second = (await ReviewCase.CompleteAsync(site, time)).Exchange;

        await using (var seed = site.Database.Open())
        {
            var w = new ReviewWorkflow(seed, time, NullLogger<ReviewWorkflow>.Instance);
            Assert.Equal(ReviewOutcome.Saved, await w.SaveAsync(first.SharerId, first.Id, null, Input("First")));
            Assert.Equal(ReviewOutcome.Saved, await w.SaveAsync(second.SharerId, second.Id, null, Input("Second")));
        }

        time.SetUtcNow(start.AddDays(15));
        var options = new DbContextOptionsBuilder<MarketConnectDbContext>()
            .UseSqlServer(site.Database.Open().Database.GetConnectionString())
            .AddInterceptors(new FailFirstRelease())
            .Options;

        var log = new CapturingLogger<ReviewWorkflow>();
        await using (var failingDb = new MarketConnectDbContext(options))
        {
            await new ReviewWorkflow(failingDb, time, log).SweepAsync();
        }
        var (level, error) = Assert.Single(log.Entries);
        Assert.Equal(LogLevel.Error, level);
        Assert.IsType<DbUpdateException>(error);

        await using var check = site.Database.Open();
        var firstRow = await check.SharingReviews.AsNoTracking().SingleAsync(r => r.ExchangeId == first.Id);
        var secondRow = await check.SharingReviews.AsNoTracking().SingleAsync(r => r.ExchangeId == second.Id);
        Assert.Null(firstRow.PublishedAt);
        Assert.NotNull(secondRow.PublishedAt);
        var secondPublishedAt = secondRow.PublishedAt;

        // Next tick retries and publishes the first without changing the second.
        time.Advance(TimeSpan.FromMinutes(1));
        await new ReviewWorkflow(check, time, NullLogger<ReviewWorkflow>.Instance).SweepAsync();
        Assert.NotNull((await check.SharingReviews.AsNoTracking().SingleAsync(r => r.ExchangeId == first.Id)).PublishedAt);
        Assert.Equal(secondPublishedAt, (await check.SharingReviews.AsNoTracking().SingleAsync(r => r.ExchangeId == second.Id)).PublishedAt);
    }
}
