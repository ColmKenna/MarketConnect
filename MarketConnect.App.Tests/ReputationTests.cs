using System.Net;
using AngleSharp.Html.Parser;
using MarketConnect.Data;
using MarketConnect.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;

namespace MarketConnect.App.Tests;

[Collection(RequestSiteCollection.Name), Trait("Story", "US-0063")]
public sealed class ReputationTests(RequestSite site)
{
    private static readonly Locality Maynooth = Localities.Find("Maynooth")!;

    private async Task<Listing> SeedActiveListingAsync(Guid ownerId, string title)
    {
        await using var db = site.Database.Open();
        var listing = new Listing
        {
            Id = Guid.NewGuid(),
            OwnerId = ownerId,
            Kind = OfferKind.Produce,
            Title = title,
            Description = "Freshly picked garden produce",
            PickupId = Maynooth.Id,
            Quantity = 2,
            Unit = "bags",
            SpoilBy = ListingVisibility.Today(TimeProvider.System).AddDays(5)
        };
        db.Listings.Add(listing);
        await db.SaveChangesAsync();
        return listing;
    }

    private async Task<Exchange> SeedCompletedExchangeAsync(Guid sharerId, Guid seekerId, TimeProvider time, string title)
    {
        await using var db = site.Database.Open();
        var listing = new Listing
        {
            Id = Guid.NewGuid(),
            OwnerId = sharerId,
            Kind = OfferKind.Produce,
            Title = title,
            Description = "Garden produce",
            PickupId = Maynooth.Id,
            Quantity = 2,
            Unit = "bags",
            SpoilBy = ListingVisibility.Today(time).AddDays(3),
            CollectedAt = time.GetUtcNow()
        };
        var req = new ListingRequest
        {
            Id = Guid.NewGuid(),
            ListingId = listing.Id,
            SeekerId = seekerId,
            SharerId = sharerId,
            From = ListingVisibility.Today(time),
            Until = ListingVisibility.Today(time).AddDays(1),
            Purpose = "Kitchen use",
            State = RequestState.Accepted,
            CreatedAt = time.GetUtcNow().AddHours(-2),
            ExpiresAt = time.GetUtcNow().AddDays(2)
        };
        var exchange = new Exchange
        {
            Id = Guid.NewGuid(),
            RequestId = req.Id,
            ListingId = listing.Id,
            SeekerId = seekerId,
            SharerId = sharerId,
            State = ExchangeState.Completed,
            OpenedAt = time.GetUtcNow().AddHours(-1),
            EndedAt = time.GetUtcNow()
        };
        db.Listings.Add(listing);
        db.ListingRequests.Add(req);
        db.Exchanges.Add(exchange);
        await db.SaveChangesAsync();
        return exchange;
    }

    [Fact, Trait("AC", "AC-11"), Trait("AC", "AC-12"), Trait("AC", "AC-16")]
    public async Task ReputationRespectsAudienceModesAndDoesNotDiluteSkippedAspects()
    {
        var time = new FakeTimeProvider(new DateTimeOffset(2026, 12, 1, 10, 0, 0, TimeSpan.Zero));
        var c1 = await ReviewCase.CompleteAsync(site, time);
        var james = c1.Seeker;
        var sarah = c1.Sharer;
        var activeListing = await SeedActiveListingAsync(james.Id, "James Tomatoes");

        // Second completed exchange for James with another member.
        var c2 = await ReviewCase.CompleteAsync(site, time);
        var e2 = await SeedCompletedExchangeAsync(c2.Sharer.Id, james.Id, time, "Cian Carrots");

        using var visitor = site.Client(null);
        using var viewer = site.Client(c2.Seeker.Subject);

        // Before publication: private review must not appear on profile or listing.
        await using (var db = site.Database.Open())
        {
            var reviews = new ReviewWorkflow(db, time, NullLogger<ReviewWorkflow>.Instance);
            Assert.Equal(ReviewOutcome.Saved, await reviews.SaveAsync(sarah.Id, c1.Exchange.Id, null,
                new ReviewInput { Overall = 5, Communication = 4, Feedback = "Great <script>alert(1)</script> pickup" }));
        }

        var beforeProfile = await viewer.GetStringAsync($"/profiles/{james.Id}");
        Assert.Contains("No reviews yet", beforeProfile);
        Assert.DoesNotContain("Great", beforeProfile);
        var beforeListing = await visitor.GetStringAsync($"/Listings/Details/{activeListing.Id}");
        Assert.Contains("No ratings yet", beforeListing);

        // Publish both pairs: James gets overall 5 (Communication 4) and overall 3 (no aspects).
        await using (var db = site.Database.Open())
        {
            var reviews = new ReviewWorkflow(db, time, NullLogger<ReviewWorkflow>.Instance);
            Assert.Equal(ReviewOutcome.Saved, await reviews.SaveAsync(james.Id, c1.Exchange.Id, null,
                new ReviewInput { Overall = 5, Feedback = "Lovely apples" }));
            Assert.Equal(ReviewOutcome.Saved, await reviews.SaveAsync(c2.Sharer.Id, e2.Id, null,
                new ReviewInput { Overall = 3, Feedback = "Collected on time" }));
            Assert.Equal(ReviewOutcome.Saved, await reviews.SaveAsync(james.Id, e2.Id, null,
                new ReviewInput { Overall = 4, Feedback = "Fresh carrots" }));
        }

        // Anonymous visitor on listing sees aggregate only — no review text or author names.
        var publicListing = await visitor.GetStringAsync($"/Listings/Details/{activeListing.Id}");
        Assert.Contains("4 out of 5 from 2 reviews", publicListing);
        Assert.DoesNotContain("Collected on time", publicListing);
        Assert.DoesNotContain("Great &lt;script&gt;", publicListing);

        // Signed-in Member sees full reputation on both Private and Standard profiles, with encoded HTML and no fabricated aspects.
        foreach (var isPrivate in new[] { true, false })
        {
            await using (var db = site.Database.Open())
                await db.Profiles.Where(p => p.Id == james.Id).ExecuteUpdateAsync(s => s.SetProperty(p => p.IsPrivate, isPrivate));

            var profileHtml = await viewer.GetStringAsync($"/profiles/{james.Id}");
            Assert.Contains("4 out of 5 from 2 reviews", profileHtml);
            Assert.Contains("Communication: 4 out of 5 (1 answer)", profileHtml);
            Assert.DoesNotContain("Punctuality:", profileHtml);
            Assert.DoesNotContain("Quality and condition of produce:", profileHtml);
            Assert.Contains(sarah.ProfileName, profileHtml);
            Assert.Contains("Great &lt;script&gt;alert(1)&lt;/script&gt; pickup", profileHtml);
            Assert.DoesNotContain("<script>alert(1)</script>", profileHtml);
            Assert.Contains("Collected on time", profileHtml);
        }
    }

    [Fact, Trait("AC", "AC-11")]
    public async Task RequestPagesShowPublishedReputationOfTheOtherParty()
    {
        var time = new FakeTimeProvider(new DateTimeOffset(2026, 12, 1, 10, 0, 0, TimeSpan.Zero));
        var c = await ReviewCase.CompleteAsync(site, time);
        var james = c.Seeker;
        var sarah = c.Sharer;
        await using (var db = site.Database.Open())
        {
            var reviews = new ReviewWorkflow(db, time, NullLogger<ReviewWorkflow>.Instance);
            Assert.Equal(ReviewOutcome.Saved, await reviews.SaveAsync(sarah.Id, c.Exchange.Id, null,
                new ReviewInput { Overall = 4, Feedback = "Collected on time" }));
            Assert.Equal(ReviewOutcome.Saved, await reviews.SaveAsync(james.Id, c.Exchange.Id, null,
                new ReviewInput { Overall = 5, Feedback = "Lovely apples" }));
        }
        var listing = await SeedActiveListingAsync(sarah.Id, "Sarah Courgettes");

        // The Seeker's request form shows the Sharer's published rating.
        using var jamesClient = site.Client(james.Subject);
        var form = await jamesClient.GetStringAsync($"/Listings/Request/{listing.Id}");
        Assert.Contains("5 out of 5 from 1 review", form);
        Assert.DoesNotContain("No ratings yet", form);

        // The Sharer's request details show the Seeker's published rating.
        var requestId = Guid.NewGuid();
        await using (var db = site.Database.Open())
        {
            // The site runs on the real clock, so the request must be open now.
            var now = TimeProvider.System.GetUtcNow();
            var today = ListingVisibility.Today(TimeProvider.System);
            db.ListingRequests.Add(new ListingRequest
            {
                Id = requestId,
                ListingId = listing.Id,
                SeekerId = james.Id,
                SharerId = sarah.Id,
                From = today,
                Until = today.AddDays(1),
                Purpose = "Kitchen use",
                State = RequestState.Open,
                CreatedAt = now,
                ExpiresAt = now.AddDays(7)
            });
            await db.SaveChangesAsync();
        }
        using var sarahClient = site.Client(sarah.Subject);
        var details = await sarahClient.GetStringAsync($"/Requests/Details/{requestId}");
        var requestedBy = details[details.IndexOf("<h2>Requested by</h2>", StringComparison.Ordinal)..];
        Assert.Contains("4 out of 5 from 1 review", requestedBy);
        Assert.DoesNotContain("No ratings yet", requestedBy);
    }

    [Fact, Trait("AC", "AC-11")]
    public async Task ListingPreviewShowsTheOwnersPublishedReputation()
    {
        var time = new FakeTimeProvider(new DateTimeOffset(2026, 12, 1, 10, 0, 0, TimeSpan.Zero));
        var c = await ReviewCase.CompleteAsync(site, time);
        var sarah = c.Sharer;
        await using (var db = site.Database.Open())
        {
            var reviews = new ReviewWorkflow(db, time, NullLogger<ReviewWorkflow>.Instance);
            Assert.Equal(ReviewOutcome.Saved, await reviews.SaveAsync(sarah.Id, c.Exchange.Id, null,
                new ReviewInput { Overall = 4, Feedback = "Collected on time" }));
            Assert.Equal(ReviewOutcome.Saved, await reviews.SaveAsync(c.Seeker.Id, c.Exchange.Id, null,
                new ReviewInput { Overall = 5, Feedback = "Lovely apples" }));
        }

        using var client = site.Client(sarah.Subject);
        using var document = new HtmlParser().ParseDocument(await client.GetStringAsync("/Listings/Edit?kind=Produce"));
        var fields = new[] { "__RequestVerificationToken", "Kind", "PublicationId", "Version" }
            .ToDictionary(name => name,
                name => document.QuerySelector($"form input[name={name}]")!.GetAttribute("value") ?? "");
        fields["Input.Title"] = "Sarah Beetroot";
        fields["Input.Description"] = "Freshly pulled";
        fields["Input.Pickup"] = Maynooth.Name;
        fields["Input.Quantity"] = "2";
        fields["Input.Unit"] = "kg";
        fields["Input.SpoilBy"] = ListingVisibility.Today(TimeProvider.System).AddDays(3).ToString("yyyy-MM-dd");
        fields["action"] = "save";
        using var response = await client.PostAsync("/Listings/Edit", new FormUrlEncodedContent(fields));

        var preview = await response.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Sarah Beetroot", preview);
        Assert.Contains("5 out of 5 from 1 review", preview);
        Assert.DoesNotContain("No ratings yet", preview);
    }

    [Fact, Trait("AC", "AC-15")]
    public async Task EditingPublishedReviewAfterDeadlineReplacesScoreAndShowsEditedDateWithoutChangingCount()
    {
        var start = new DateTimeOffset(2026, 12, 1, 10, 0, 0, TimeSpan.Zero);
        var time = new FakeTimeProvider(start);
        var c = await ReviewCase.CompleteAsync(site, time);
        var e = c.Exchange;

        await using (var db = site.Database.Open())
        {
            var reviews = new ReviewWorkflow(db, time, NullLogger<ReviewWorkflow>.Instance);
            Assert.Equal(ReviewOutcome.Saved, await reviews.SaveAsync(e.SharerId, e.Id, null,
                new ReviewInput { Overall = 3, Feedback = "Initial score" }));
            // Advance past 14-day deadline and publish lone review.
            time.SetUtcNow(start.AddDays(14));
            await reviews.SweepAsync();
        }

        using var viewer = site.Client(c.Seeker.Subject);
        var before = await viewer.GetStringAsync($"/profiles/{e.SeekerId}");
        Assert.Contains("3 out of 5 from 1 review", before);
        Assert.DoesNotContain("Edited", before);

        // Sarah edits her published review after the deadline.
        await using (var db = site.Database.Open())
        {
            var reviews = new ReviewWorkflow(db, time, NullLogger<ReviewWorkflow>.Instance);
            time.Advance(TimeSpan.FromDays(2));
            var own = (await reviews.LoadAsync(e.SharerId, e.Id))!.Own!;
            var originalPublished = own.PublishedAt;
            Assert.Equal(ReviewOutcome.Saved, await reviews.SaveAsync(e.SharerId, e.Id, own.Version,
                new ReviewInput { Overall = 5, Feedback = "Revised after thinking about it" }));
            // Window stays closed for James.
            Assert.Equal(ReviewOutcome.Closed, await reviews.SaveAsync(e.SeekerId, e.Id, null,
                new ReviewInput { Overall = 5, Feedback = "Late attempt" }));
            var updated = (await reviews.LoadAsync(e.SharerId, e.Id))!.Own!;
            Assert.Equal(originalPublished, updated.PublishedAt);
            Assert.NotNull(updated.EditedAt);
        }

        var after = await viewer.GetStringAsync($"/profiles/{e.SeekerId}");
        Assert.Contains("5 out of 5 from 1 review", after);
        Assert.Contains("Revised after thinking about it", after);
        Assert.Contains("Edited", after);
        Assert.DoesNotContain("Initial score", after);
    }

    [Fact, Trait("AC", "AC-16")]
    public async Task ProfileReviewsPageOlderFeedbackAndClampExtremePageNumbers()
    {
        var time = new FakeTimeProvider(new DateTimeOffset(2026, 12, 1, 10, 0, 0, TimeSpan.Zero));
        var c = await ReviewCase.CompleteAsync(site, time);
        var recipient = c.Seeker;

        await using (var db = site.Database.Open())
        {
            var reviews = new ReviewWorkflow(db, time, NullLogger<ReviewWorkflow>.Instance);
            for (var i = 1; i <= 12; i++)
            {
                time.Advance(TimeSpan.FromHours(1));
                var ex = await SeedCompletedExchangeAsync(c.Sharer.Id, recipient.Id, time, $"Batch {i}");
                Assert.Equal(ReviewOutcome.Saved, await reviews.SaveAsync(c.Sharer.Id, ex.Id, null,
                    new ReviewInput { Overall = 5, Feedback = $"Feedback item {i:D2}" }));
                Assert.Equal(ReviewOutcome.Saved, await reviews.SaveAsync(recipient.Id, ex.Id, null,
                    new ReviewInput { Overall = 5, Feedback = $"Reply {i:D2}" }));
            }
        }

        using var client = site.Client(recipient.Subject);
        var page1 = await client.GetStringAsync($"/profiles/{recipient.Id}");
        Assert.Contains("5 out of 5 from 12 reviews", page1);
        Assert.Contains("Feedback item 12", page1);
        Assert.DoesNotContain("Feedback item 01", page1);
        Assert.Contains("Older reviews", page1);

        var page2 = await client.GetStringAsync($"/profiles/{recipient.Id}?reviewPage=2");
        Assert.Contains("Feedback item 01", page2);
        Assert.Contains("Newer reviews", page2);

        using var overflow = await client.GetAsync($"/profiles/{recipient.Id}?reviewPage=2147483647");
        Assert.Equal(HttpStatusCode.OK, overflow.StatusCode);
    }
}
