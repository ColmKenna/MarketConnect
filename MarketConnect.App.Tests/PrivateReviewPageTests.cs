using System.Data.Common;
using System.Net;
using AngleSharp.Html.Parser;
using MarketConnect.Data;
using MarketConnect.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace MarketConnect.App.Tests;

[Collection(RequestSiteCollection.Name), Trait("Story", "US-0063")]
public sealed class PrivateReviewPageTests(RequestSite site)
{
    private static string Path(Guid id) => $"/Exchanges/Review/{id}";

    private static Task<HttpResponseMessage> Post(HttpClient client, Guid id, string html, string text,
        params (string Key, string Value)[] extra)
    {
        using var document = new HtmlParser().ParseDocument(html);
        var fields = new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = document.QuerySelector("input[name=__RequestVerificationToken]")!.GetAttribute("value")!,
            ["Input.Feedback"] = text, ["Input.Overall"] = "4"
        };
        var version = document.QuerySelector("input[name=Version]")?.GetAttribute("value");
        if (!string.IsNullOrEmpty(version)) fields["Version"] = version;
        foreach (var (key, value) in extra) fields[key] = value;
        return client.PostAsync(Path(id), new FormUrlEncodedContent(fields));
    }

    [Fact, Trait("AC", "AC-8"), Trait("AC", "AC-11"), Trait("AC", "AC-10")]
    public async Task PrivateReviewStaysWithTheSignedInAuthorEvenWithForgedIds()
    {
        var c = await ReviewCase.CompleteAsync(site, TimeProvider.System);
        var e = c.Exchange;
        using var sarah = site.Client(c.Sharer.Subject);
        using var james = site.Client(c.Seeker.Subject);
        var path = Path(e.Id);
        var html = await sarah.GetStringAsync(path);
        Assert.Contains("James", html);
        Assert.Contains("Sarah", html);
        Assert.Contains("Communication", html);
        Assert.Contains("Punctuality", html);
        Assert.Contains("Friendliness and respect", html);
        Assert.DoesNotContain("Input.Accuracy", html);
        Assert.DoesNotContain("Input.Quality", html);
        Assert.Contains("Maybe later", html);
        Assert.Contains(e.EndedAt!.Value.AddDays(14).ToString("O"), WebUtility.HtmlDecode(html));
        const string privateText = "Private comment about apples";
        using var saved = await Post(sarah, e.Id, html, privateText,
            ("AuthorId", e.SeekerId.ToString()), ("RecipientId", e.SharerId.ToString()));
        Assert.Equal(HttpStatusCode.Redirect, saved.StatusCode);
        var own = await sarah.GetStringAsync(path);
        Assert.Contains(privateText, own);
        Assert.Contains("Only you", own);
        var other = await james.GetStringAsync(path + "?authorId=" + e.SharerId);
        Assert.Contains("Input.Accuracy", other);
        Assert.Contains("Input.Quality", other);
        Assert.DoesNotContain(privateText, other);
        foreach (var url in new[] { $"/Exchanges/Details/{e.Id}", "/Activity", $"/profiles/{e.SeekerId}" })
            Assert.DoesNotContain(privateText, await james.GetStringAsync(url));
        using var duplicate = await Post(sarah, e.Id, html, "Duplicate");
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        using var edit = await Post(sarah, e.Id, own, "Updated feedback");
        Assert.Equal(HttpStatusCode.Redirect, edit.StatusCode);
        using var stale = await Post(sarah, e.Id, own, "Old tab");
        Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);
        await using var db = site.Database.Open();
        var row = await db.SharingReviews.SingleAsync(r => r.ExchangeId == e.Id);
        Assert.Equal(e.SharerId, row.AuthorId);
        Assert.Equal(e.SeekerId, row.RecipientId);
        Assert.Equal("Updated feedback", row.Feedback);
    }

    [Fact, Trait("AC", "AC-7")]
    public async Task DirectReviewRequestsEnforceSessionMembershipSuspensionAndPreview()
    {
        var c = await ReviewCase.CompleteAsync(site, TimeProvider.System);
        var other = await ReviewCase.CompleteAsync(site, TimeProvider.System);
        var id = c.Exchange.Id;
        using var visitor = site.Client(null);
        using var stranger = site.Client(other.Seeker.Subject);
        using var author = site.Client(c.Sharer.Subject);
        var own = await author.GetStringAsync(Path(id));
        using var anonymous = await visitor.GetAsync(Path(id));
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        using var anonymousPost = await visitor.PostAsync(Path(id), null);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymousPost.StatusCode);
        using var read = await stranger.GetAsync(Path(id));
        Assert.Equal(HttpStatusCode.NotFound, read.StatusCode);
        using var forged = await Post(stranger, id, await stranger.GetStringAsync(Path(other.Exchange.Id)), "Forged");
        Assert.Equal(HttpStatusCode.NotFound, forged.StatusCode);
        await using var disabled = site.WithSetting("Features:ProduceHandover", "false");
        using var off = disabled.CreateClient(new() { BaseAddress = new Uri("https://localhost"), AllowAutoRedirect = false });
        off.DefaultRequestHeaders.Add(RequestSite.SubjectHeader, c.Sharer.Subject);
        var details = await off.GetStringAsync($"/Exchanges/Details/{id}");
        Assert.DoesNotContain(Path(id), details);
        using var offRead = await off.GetAsync(Path(id));
        using var offWrite = await Post(off, id, details, "Disabled");
        Assert.Equal(HttpStatusCode.NotFound, offRead.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, offWrite.StatusCode);
        await using var db = site.Database.Open();
        await db.Profiles.Where(p => p.Id == c.Sharer.Id).ExecuteUpdateAsync(set => set.SetProperty(p => p.Suspended, true));
        using var suspended = await author.GetAsync(Path(id));
        using var suspendedPost = await Post(author, id, own, "Suspended");
        Assert.Equal("/Suspended", suspended.Headers.Location?.OriginalString);
        Assert.Equal("/Suspended", suspendedPost.Headers.Location?.OriginalString);
        Assert.False(await db.SharingReviews.AnyAsync(r => r.ExchangeId == id));
    }

    [Theory, Trait("AC", "AC-9"), Trait("AC", "AC-18")]
    [InlineData(" ", "")]
    [InlineData("501", "6")]
    [InlineData("Keep my comment", "bad")]
    public async Task InvalidFormReportsEachFieldAndKeepsFeedback(string text, string score)
    {
        var c = await ReviewCase.CompleteAsync(site, TimeProvider.System);
        var id = c.Exchange.Id;
        using var client = site.Client(c.Sharer.Subject);
        if (text == "501") text = new string('x', 501);
        using var response = await Post(client, id, await client.GetStringAsync(Path(id)), text,
            ("Input.Overall", score), ("Input.Accuracy", "5"), ("Input.Communication", "0"));
        var result = await response.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Overall", result);
        Assert.Contains("Only the Seeker", result);
        Assert.Contains("between 1 and 5", result);
        if (text != "Keep my comment") Assert.Contains("1 to 500", result);
        if (text.Length > 1) Assert.Contains(text, result);
        await using var db = site.Database.Open();
        Assert.False(await db.SharingReviews.AnyAsync(r => r.ExchangeId == id));
    }

    private sealed class FailReviewOnce : SaveChangesInterceptor
    {
        private bool failed;
        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData,
            InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            if (!failed && eventData.Context!.ChangeTracker.Entries<SharingReview>().Any())
            {
                failed = true;
                throw new DbUpdateException("Injected review failure");
            }
            return base.SavingChangesAsync(eventData, result, cancellationToken);
        }
    }

    [Fact, Trait("AC", "AC-14")]
    public async Task SubmittingAfterTheWindowClosesShowsTheClosedNotice()
    {
        var c = await ReviewCase.CompleteAsync(site, TimeProvider.System);
        var id = c.Exchange.Id;
        using var client = site.Client(c.Seeker.Subject);
        var form = await client.GetStringAsync(Path(id));

        // The form was opened in time, but the window closes before it is submitted.
        await using var db = site.Database.Open();
        var ended = TimeProvider.System.GetUtcNow() - ExchangeRules.ReviewWindow - TimeSpan.FromMinutes(1);
        await db.Exchanges.Where(x => x.Id == id).ExecuteUpdateAsync(s => s.SetProperty(x => x.EndedAt, ended));
        using var response = await Post(client, id, form, "Too late");

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Contains("The 14-day review window closed", await response.Content.ReadAsStringAsync());
        Assert.False(await db.SharingReviews.AnyAsync(r => r.ExchangeId == id));
    }

    // Lets the save run, then fails the review page reload that follows it. Only commands for this exchange count,
    // so the host's background sweeps, which lock other exchanges, can't arm it early.
    private sealed class FailReloadAfterSave(Guid exchangeId) : DbCommandInterceptor
    {
        private volatile bool saving;

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result,
            CancellationToken cancellationToken = default)
        {
            var sql = command.CommandText;
            var forExchange = command.Parameters.Cast<DbParameter>().Any(p => p.Value is Guid value && value == exchangeId);
            if (forExchange && sql.Contains("UPDLOCK", StringComparison.Ordinal)) saving = true;
            else if (saving && forExchange && sql.Contains("LEFT JOIN", StringComparison.Ordinal)
                     && sql.Contains("[SharingReviews]", StringComparison.Ordinal))
                throw new DbUpdateException("Injected reload failure");
            return base.ReaderExecutingAsync(command, eventData, result, cancellationToken);
        }
    }

    [Fact, Trait("AC", "AC-9")]
    public async Task ReloadFailureAfterRefusedSavePreservesInputForRetry()
    {
        var c = await ReviewCase.CompleteAsync(site, TimeProvider.System);
        var id = c.Exchange.Id;
        await using var host = site.WithInterceptor(new FailReloadAfterSave(id));
        using var client = host.CreateClient(new() { BaseAddress = new Uri("https://localhost"), AllowAutoRedirect = false });
        client.DefaultRequestHeaders.Add(RequestSite.SubjectHeader, c.Seeker.Subject);
        var tooLong = new string('x', ExchangeRules.ReviewFeedbackMaxLength + 1);

        using var failed = await Post(client, id, await client.GetStringAsync(Path(id)), tooLong);

        var html = await failed.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.ServiceUnavailable, failed.StatusCode);
        Assert.Contains(tooLong, html);
        Assert.Contains("Try again", html);
    }

    [Fact, Trait("AC", "AC-9")]
    public async Task StorageFailurePreservesInputForRetry()
    {
        var c = await ReviewCase.CompleteAsync(site, TimeProvider.System);
        var id = c.Exchange.Id;
        await using var host = site.WithInterceptor(new FailReviewOnce());
        using var client = host.CreateClient(new() { BaseAddress = new Uri("https://localhost"), AllowAutoRedirect = false });
        client.DefaultRequestHeaders.Add(RequestSite.SubjectHeader, c.Seeker.Subject);
        using var failed = await Post(client, id, await client.GetStringAsync(Path(id)), "Keep this feedback");
        var html = await failed.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.ServiceUnavailable, failed.StatusCode);
        Assert.Contains("Keep this feedback", html);
        Assert.Contains("Try again", html);
        using var retry = await Post(client, id, html, "Keep this feedback");
        Assert.Equal(HttpStatusCode.Redirect, retry.StatusCode);
        await using var db = site.Database.Open();
        Assert.Equal(1, await db.SharingReviews.CountAsync(r => r.ExchangeId == id));
    }
}
