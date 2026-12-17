using MarketConnect.Data;
using MarketConnect.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;

namespace MarketConnect.App.Tests;

[Collection(RequestSiteCollection.Name), Trait("Story", "US-0063")]
public sealed class ReviewAttributionTests(RequestSite site)
{
    [Fact, Trait("AC", "AC-17")]
    public async Task ErasedAuthorShowsFormerMemberWithoutProfileLinkWhileKeepingScoreAndCount()
    {
        var time = new FakeTimeProvider(new DateTimeOffset(2026, 12, 1, 10, 0, 0, TimeSpan.Zero));
        var c = await ReviewCase.CompleteAsync(site, time);
        var e = c.Exchange;
        var erasedAuthorId = Guid.NewGuid();
        var publishedAt = time.GetUtcNow().AddDays(2);

        // Insert a published review whose AuthorId has no matching SharingProfile row (simulating M2 profile erasure
        // after SharingReviews dropped its Profiles FK so retained reviews survive deletion).
        await using (var db = site.Database.Open())
        {
            db.SharingReviews.Add(new SharingReview
            {
                ExchangeId = e.Id,
                AuthorId = erasedAuthorId,
                RecipientId = e.SeekerId,
                AuthorRole = ReviewRole.Sharer,
                Overall = 5,
                Communication = 4,
                Feedback = "Retained feedback from an erased account",
                SubmittedAt = publishedAt,
                UpdatedAt = publishedAt,
                PublishedAt = publishedAt
            });
            await db.SaveChangesAsync();
        }

        // Verify both the query projection and the rendered signed-in profile page.
        await using (var db = site.Database.Open())
        {
            var page = await new ReviewWorkflow(db, time, NullLogger<ReviewWorkflow>.Instance).PublishedForAsync(e.SeekerId);
            Assert.Equal(1, page.Summary.ReviewCount);
            Assert.Equal(5, page.Summary.OverallAverage);
            var item = Assert.Single(page.Items);
            Assert.Null(item.AuthorName);
            Assert.Equal("Retained feedback from an erased account", item.Feedback);
        }

        using var viewer = site.Client(c.Sharer.Subject);
        var html = await viewer.GetStringAsync($"/profiles/{e.SeekerId}");
        Assert.Contains("5 out of 5 from 1 review", html);
        Assert.Contains("Communication: 4 out of 5 (1 answer)", html);
        Assert.Contains(ExchangeRules.FormerMember, html);
        Assert.Contains("Retained feedback from an erased account", html);
        Assert.DoesNotContain($"/profiles/{erasedAuthorId}", html);
    }
}
