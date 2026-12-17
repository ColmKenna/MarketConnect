using System.Net;
using AngleSharp.Html.Parser;
using MarketConnect.Data;
using MarketConnect.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;

namespace MarketConnect.App.Tests;

// The background review sweep runs on the real clock, so these loans end now and their deadlines lie ahead.
[Collection(RequestSiteCollection.Name), Trait("Story", "US-0064")]
public sealed class LoanReviewTests(RequestSite site)
{
    private readonly FakeTimeProvider time = new(DateTimeOffset.UtcNow);

    private ReviewWorkflow Reviews(MarketConnectDbContext db) => new(db, time, NullLogger<ReviewWorkflow>.Instance);

    private static ReviewInput Input(string text = "Returned clean and on time") => new() { Overall = 4, Feedback = text };

    [Fact, Trait("AC", "AC-22")]
    public async Task ReturnedLoanReviewsPublishTogetherWithTheSeekersConditionScore()
    {
        var c = await LoanCase.ReturnAsync(site, time);
        await using var db = site.Database.Open();
        var reviews = Reviews(db);

        var view = await reviews.LoadAsync(c.Seeker.Id, c.Exchange.Id);
        Assert.Equal((OfferKind.Item, c.Exchange.EndedAt!.Value + ExchangeRules.ReviewWindow), (view!.Kind, view.Deadline));
        var james = new ReviewInput { Overall = 5, Communication = 4, Punctuality = 3, Respect = 5, Accuracy = 4,
            ItemCondition = 2, Feedback = "Worked well, but the chuck was loose" };
        Assert.Equal(ReviewOutcome.Saved, await reviews.SaveAsync(c.Seeker.Id, c.Exchange.Id, null, james));
        var own = await db.SharingReviews.AsNoTracking().SingleAsync(r => r.ExchangeId == c.Exchange.Id);
        Assert.Equal((2, (int?)null, (DateTimeOffset?)null), (own.ItemCondition!.Value, own.Quality, own.PublishedAt));

        time.Advance(TimeSpan.FromHours(1));
        Assert.Equal(ReviewOutcome.Saved, await reviews.SaveAsync(c.Sharer.Id, c.Exchange.Id, null, Input()));
        var published = await db.SharingReviews.AsNoTracking().Where(r => r.ExchangeId == c.Exchange.Id).ToListAsync();
        Assert.Equal(2, published.Count);
        Assert.All(published, r => Assert.Equal(time.GetUtcNow(), r.PublishedAt));
        Assert.Null(published.Single(r => r.AuthorId == c.Sharer.Id).ItemCondition);
    }

    [Theory, Trait("AC", "AC-22")]
    [InlineData("item", "seeker", "Quality", "Quality and condition applies only to produce.")]
    [InlineData("item", "sharer", "ItemCondition", "Only the Seeker can rate condition of the item.")]
    [InlineData("produce", "seeker", "ItemCondition", "Condition of the item applies only to lent items.")]
    public async Task ForbiddenScoreIsRejectedAndSavesNothing(string kind, string author, string field, string message)
    {
        var e = kind == "item"
            ? (await LoanCase.ReturnAsync(site, time)).Exchange
            : (await ReviewCase.CompleteAsync(site, time)).Exchange;
        var authorId = author == "seeker" ? e.SeekerId : e.SharerId;
        var input = Input();
        if (field == "Quality") input.Quality = 3; else input.ItemCondition = 3;
        var listingKind = kind == "item" ? OfferKind.Item : OfferKind.Produce;

        Assert.Equal(new ReviewFieldError(field, message),
            Assert.Single(ReviewWorkflow.Validate(input, author == "seeker", listingKind)));
        await using var db = site.Database.Open();
        Assert.Equal(ReviewOutcome.Invalid, await Reviews(db).SaveAsync(authorId, e.Id, null, input));
        Assert.False(await db.SharingReviews.AnyAsync(r => r.ExchangeId == e.Id));
    }

    [Theory, Trait("AC", "AC-22")]
    [InlineData("on loan")]
    [InlineData("return reported")]
    [InlineData("cancelled before handover")]
    public async Task LoanStillOpenOrCancelledCannotBeReviewed(string state)
    {
        var c = state == "cancelled before handover"
            ? await LoanCase.AgreeAsync(site, time)
            : await LoanCase.StartAsync(site, time);
        await using var db = site.Database.Open();
        var exchanges = new ExchangeWorkflow(db, time);
        if (state == "return reported")
            Assert.Equal(ExchangeActionOutcome.Done, (await exchanges.ReportReturnAsync(c.Seeker.Id, c.Exchange.Id)).Outcome);
        if (state == "cancelled before handover")
            Assert.Equal(ExchangeActionOutcome.Done, (await exchanges.EndAsync(c.Sharer.Id, c.Exchange.Id,
                c.Exchange.Version, ExchangeEndReason.PlansChanged, null)).Outcome);

        var reviews = Reviews(db);
        foreach (var party in new[] { c.Seeker.Id, c.Sharer.Id })
        {
            Assert.Null(await reviews.LoadAsync(party, c.Exchange.Id));
            Assert.Equal(ReviewOutcome.NotFound, await reviews.SaveAsync(party, c.Exchange.Id, null, Input()));
        }
        Assert.False(await db.SharingReviews.AnyAsync(r => r.ExchangeId == c.Exchange.Id));
    }

    [Fact, Trait("AC", "AC-22")]
    public async Task LoneItemReviewIsRemindedAndPublishedAtTheDeadlineFromTheReturn()
    {
        var c = await LoanCase.ReturnAsync(site, time);
        var returned = c.Exchange.EndedAt!.Value;
        await using var db = site.Database.Open();
        var reviews = Reviews(db);
        Assert.Equal(ReviewOutcome.Saved, await reviews.SaveAsync(c.Seeker.Id, c.Exchange.Id, null, Input()));

        time.SetUtcNow(returned + ExchangeRules.ReviewReminderDelay);
        await reviews.SweepAsync();
        var reminders = await LoanCase.Alerts(db, c.Exchange.Id, "left to review your exchange for “Garden share”").ToListAsync();
        Assert.Equal(c.Sharer.Id, Assert.Single(reminders).OwnerId);

        time.SetUtcNow(returned + ExchangeRules.ReviewWindow - TimeSpan.FromTicks(1));
        await reviews.SweepAsync();
        Assert.Null((await db.SharingReviews.AsNoTracking().SingleAsync(r => r.ExchangeId == c.Exchange.Id)).PublishedAt);

        time.SetUtcNow(returned + ExchangeRules.ReviewWindow);
        Assert.Equal(ReviewOutcome.Closed, await reviews.SaveAsync(c.Sharer.Id, c.Exchange.Id, null, Input()));
        await reviews.SweepAsync();
        Assert.Equal(time.GetUtcNow(),
            (await db.SharingReviews.AsNoTracking().SingleAsync(r => r.ExchangeId == c.Exchange.Id)).PublishedAt);
    }

    [Fact, Trait("AC", "AC-22")]
    public async Task ProfileAveragesConditionOfItemsLentApartFromProduceQuality()
    {
        var loan = await LoanCase.ReturnAsync(site, time);
        var produce = (await ReviewCase.CompleteAsync(site, time)).Exchange;
        await using (var db = site.Database.Open())
        {
            var reviews = Reviews(db);
            Assert.Equal(ReviewOutcome.Saved, await reviews.SaveAsync(loan.Seeker.Id, loan.Exchange.Id, null,
                new ReviewInput { Overall = 5, ItemCondition = 2, Feedback = "Drill worked" }));
            Assert.Equal(ReviewOutcome.Saved, await reviews.SaveAsync(loan.Sharer.Id, loan.Exchange.Id, null, Input()));
            Assert.Equal(ReviewOutcome.Saved, await reviews.SaveAsync(produce.SeekerId, produce.Id, null,
                new ReviewInput { Overall = 3, Quality = 4, Feedback = "Fresh apples" }));
            Assert.Equal(ReviewOutcome.Saved, await reviews.SaveAsync(produce.SharerId, produce.Id, null, Input()));
            // The same Sharer lent the drill and shared the produce.
            await db.SharingReviews.Where(r => r.ExchangeId == produce.Id && r.AuthorId == produce.SeekerId)
                .ExecuteUpdateAsync(s => s.SetProperty(r => r.RecipientId, loan.Sharer.Id));
        }

        using var viewer = site.Client(loan.Seeker.Subject);
        var profile = WebUtility.HtmlDecode(await viewer.GetStringAsync($"/profiles/{loan.Sharer.Id}"));
        Assert.Contains("4 out of 5 from 2 reviews", profile);
        Assert.Contains("Condition of items lent: 2 out of 5 (1 answer)", profile);
        Assert.Contains("Quality and condition of produce: 4 out of 5 (1 answer)", profile);
    }

    [Fact, Trait("AC", "AC-22"), Trait("AC", "AC-20"), Trait("AC", "AC-21")]
    public async Task ItemReviewFormAsksForConditionAndNeverMentionsProduce()
    {
        var c = await LoanCase.ReturnAsync(site, TimeProvider.System);
        var path = $"/Exchanges/Review/{c.Exchange.Id}";
        using var james = site.Client(c.Seeker.Subject);
        using var sarah = site.Client(c.Sharer.Subject);

        Assert.Contains($"href=\"{path}\">Review exchange</a>", await james.GetStringAsync($"/Exchanges/Details/{c.Exchange.Id}"));
        var form = await james.GetStringAsync(path);
        Assert.Contains("Condition of the item (optional)", form);
        Assert.Contains("Accuracy of listing description (optional)", form);
        Assert.Contains("name=\"Input.ItemCondition\"", form);
        Assert.DoesNotContain("produce", form, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Input.Quality", form);
        var sharerForm = await sarah.GetStringAsync(path);
        Assert.DoesNotContain("Input.ItemCondition", sharerForm);
        Assert.DoesNotContain("Input.Accuracy", sharerForm);

        using var forged = await PostAsync(james, path, form, ("Input.Quality", "5"));
        Assert.Equal(HttpStatusCode.OK, forged.StatusCode);
        Assert.Contains("Quality and condition applies only to produce.", WebUtility.HtmlDecode(await forged.Content.ReadAsStringAsync()));
        await using var db = site.Database.Open();
        Assert.False(await db.SharingReviews.AnyAsync(r => r.ExchangeId == c.Exchange.Id));

        using var saved = await PostAsync(james, path, form, ("Input.ItemCondition", "4"));
        Assert.Equal(HttpStatusCode.Redirect, saved.StatusCode);
        Assert.Equal(4, (await db.SharingReviews.AsNoTracking().SingleAsync(r => r.ExchangeId == c.Exchange.Id)).ItemCondition);
        Assert.Contains("value=\"4\" checked=\"checked\"", await james.GetStringAsync(path));
    }

    [Fact, Trait("AC", "AC-22")]
    public async Task ItemReviewsReturnNotFoundWithoutTheHandoverSwitchAndToStrangers()
    {
        var c = await LoanCase.ReturnAsync(site, TimeProvider.System);
        var path = $"/Exchanges/Review/{c.Exchange.Id}";
        await using (var host = site.WithSetting("Features:Handover", "false"))
        {
            using var client = host.CreateClient(new() { BaseAddress = new Uri("https://localhost"), AllowAutoRedirect = false });
            client.DefaultRequestHeaders.Add(RequestSite.SubjectHeader, c.Seeker.Subject);
            using var review = await client.GetAsync(path);
            Assert.Equal(HttpStatusCode.NotFound, review.StatusCode);
            Assert.DoesNotContain("Review exchange", await client.GetStringAsync($"/Exchanges/Details/{c.Exchange.Id}"));
        }

        await using var db = site.Database.Open();
        var stranger = new SharingProfile { Issuer = site.Issuer, Subject = Guid.NewGuid().ToString(), ProfileName = "Aoife" };
        db.Profiles.Add(stranger);
        await db.SaveChangesAsync();
        using var aoife = site.Client(stranger.Subject);
        using var denied = await aoife.GetAsync(path);
        Assert.Equal(HttpStatusCode.NotFound, denied.StatusCode);
    }

    private static Task<HttpResponseMessage> PostAsync(HttpClient client, string path, string html,
        params (string Key, string Value)[] extra)
    {
        using var document = new HtmlParser().ParseDocument(html);
        var fields = new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = document.QuerySelector("input[name=__RequestVerificationToken]")!.GetAttribute("value")!,
            ["Input.Overall"] = "5", ["Input.Feedback"] = "Handy drill, returned on time"
        };
        foreach (var (key, value) in extra) fields[key] = value;
        return client.PostAsync(path, new FormUrlEncodedContent(fields));
    }
}
