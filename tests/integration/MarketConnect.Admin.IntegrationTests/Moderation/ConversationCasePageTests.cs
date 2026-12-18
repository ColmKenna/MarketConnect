using System.Net;
using System.Security.Claims;
using System.Text.RegularExpressions;
using MarketConnect.Admin.Data;
using MarketConnect.Admin.Tests.Infrastructure;
using MarketConnect.Data;
using MarketConnect.Domain;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace MarketConnect.Admin.Tests.Moderation;

// The Moderator's case page for a reported conversation: content stays hidden until opened, and each view is audited.
[Trait("Story", "US-0062"), Trait("AC", "AC-9")]
public sealed partial class ConversationCasePageTests(AdminWebFactory factory, ModeratorDatabaseFixture database)
    : IClassFixture<AdminWebFactory>, IClassFixture<ModeratorDatabaseFixture>
{
    private const string Issuer = "https://identity.test";
    // AdminWebFactory's "non-admin" identity: a staff account without the SysAdmin role.
    private const string Staff = "admin-test-id";

    private WebApplicationFactory<Program> CreateHost(MarketConnectDbContext db) =>
        factory.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("ConnectionStrings:MarketConnectDb", db.Database.GetConnectionString());
            builder.UseSetting("Registration:Authority", Issuer);
            builder.ConfigureTestServices(services => services.PostConfigure<IdentityOptions>(o =>
                o.ClaimsIdentity.UserIdClaimType = ClaimTypes.NameIdentifier));
        });

    private static HttpClient StaffClient(WebApplicationFactory<Program> host)
    {
        var client = host.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        client.DefaultRequestHeaders.Add("X-Test-Auth", "non-admin");
        return client;
    }

    [GeneratedRegex("name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"")]
    private static partial Regex AntiforgeryToken();

    // Niamh reported her conversation with Dara about the ladder. The exchange is written directly: these tests are
    // about the case page, not the exchange workflow.
    private static async Task<(Guid CaseId, Guid ExchangeId)> ReportedConversationAsync(MarketConnectDbContext db, bool moderator)
    {
        var flow = new ModerationWorkflow(db, TimeProvider.System);
        await flow.PermissionAsync("sysadmin", Staff, moderator);
        var dara = new SharingProfile { Issuer = Issuer, Subject = $"dara-{Guid.NewGuid():N}", ProfileName = "Dara" };
        var niamh = new SharingProfile { Issuer = Issuer, Subject = $"niamh-{Guid.NewGuid():N}", ProfileName = "Niamh" };
        var ladder = new Listing { Id = Guid.NewGuid(), OwnerId = dara.Id, Owner = dara, Kind = OfferKind.Item,
            Title = "Ladder", Description = "Aluminium extension ladder", PickupId = 1 };
        var now = DateTimeOffset.UtcNow;
        var today = DateOnly.FromDateTime(now.UtcDateTime);
        var request = new ListingRequest
        {
            ListingId = ladder.Id, SeekerId = niamh.Id, SharerId = dara.Id, Purpose = "Clearing gutters on a bungalow",
            From = today.AddDays(1), WindowDays = 7, CreatedAt = now, ExpiresAt = now.AddDays(7), State = RequestState.Accepted
        };
        db.AddRange(dara, niamh, ladder, request);
        await db.SaveChangesAsync();
        var exchange = new Exchange
        {
            RequestId = request.Id, ListingId = ladder.Id, SeekerId = niamh.Id, SharerId = dara.Id,
            State = ExchangeState.Negotiating, OpenedAt = now
        };
        db.Add(exchange);
        await db.SaveChangesAsync();
        db.AddRange(
            new ExchangeMessage { ExchangeId = exchange.Id, AuthorId = niamh.Id, Body = "Can I collect on Saturday?", SentAt = now },
            new ExchangeMessage { ExchangeId = exchange.Id, AuthorId = dara.Id, Body = "Only if you ring me first.", SentAt = now.AddMinutes(1) },
            new TermsProposal { ExchangeId = exchange.Id, ProposedById = niamh.Id, HandoverOn = today.AddDays(2),
                ReturnBy = today.AddDays(3), InReturn = "Apple tart", State = ProposalState.Pending, CreatedAt = now.AddMinutes(2) });
        await db.SaveChangesAsync();
        var report = await flow.SubmitReportAsync(niamh.Id, ReportSubjectKind.Conversation, exchange.Id,
            ReportReason.HarassmentOrAbuse, "Keeps phoning me late at night");
        Assert.True(report.Accepted, report.Error);
        return (report.CaseId!.Value, exchange.Id);
    }

    // Claims the case from the queue, as a Moderator does, and returns the case page path with its claim token.
    private static async Task<string> ClaimAsync(HttpClient client, Guid caseId)
    {
        var queue = await client.GetStringAsync("/Moderation");
        using var claimed = await client.PostAsync($"/Moderation/Case/{caseId}?handler=Claim", new FormUrlEncodedContent(
            [new("__RequestVerificationToken", AntiforgeryToken().Match(queue).Groups[1].Value)]));
        Assert.Equal(HttpStatusCode.Redirect, claimed.StatusCode);
        return claimed.Headers.Location!.OriginalString;
    }

    private static Task<int> AuditCountAsync(MarketConnectDbContext db, Guid caseId, string action) =>
        db.ModerationAudits.AsNoTracking().CountAsync(a => a.CaseId == caseId && a.Action == action);

    [Fact]
    public async Task ModeratorCanBrowseHistoryAndStaleResubmissionConflicts()
    {
        await using var db = database.Open();
        var (caseId, _) = await ReportedConversationAsync(db, moderator: true);
        using var host = CreateHost(db);
        using var client = StaffClient(host);
        var workflow = new ModerationWorkflow(db, TimeProvider.System);
        var claim = await workflow.ClaimCaseAsync(Staff, Issuer, caseId);
        Assert.NotNull(claim);
        Assert.True(await workflow.DismissCaseAsync(Staff, Issuer, caseId, claim.ClaimToken, "Report reviewed"));
        Assert.Contains("Resolution: Report reviewed", await client.GetStringAsync("/Moderation/History"));
        Assert.Contains("Newer cases", await client.GetStringAsync("/Moderation/History?pageNumber=2"));
        await ReportedConversationAsync(db, moderator: true);
        var queue = await client.GetStringAsync("/Moderation");
        using var form = new FormUrlEncodedContent([
            new("__RequestVerificationToken", AntiforgeryToken().Match(queue).Groups[1].Value),
            new("approve", "true"), new("token", Guid.NewGuid().ToString())
        ]);
        using var response = await client.PostAsync($"/Moderation/Case/{caseId}?handler=ReviewResubmission", form);
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        string conflictHtml = await response.Content.ReadAsStringAsync();
        Assert.Contains("<!DOCTYPE html>", conflictHtml, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("class=\"alert alert-error\" role=\"alert\"", conflictHtml);
        Assert.Contains("Case claim expired, changed, or unavailable.", conflictHtml);
        Assert.Contains("href=\"/Moderation\"", conflictHtml);
    }

    [Fact]
    public async Task OnlyGrantedStaffCanSeeQueueAndStaleDecisionsConflict()
    {
        await using var db = database.Open();
        using var host = CreateHost(db);
        using var client = StaffClient(host);
        using var scope = host.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var staff = new ApplicationUser { Id = Staff, UserName = "reviewer", Email = "reviewer@example.test" };
        Assert.True((await users.CreateAsync(staff)).Succeeded);
        var permissions = scope.ServiceProvider.GetRequiredService<ReviewerAdministration>();
        var admin = new ClaimsPrincipal(new ClaimsIdentity([
            new Claim(ClaimTypes.NameIdentifier, "sysadmin"), new Claim(ClaimTypes.Role, Config.SysAdminRole)
        ], "test"));
        Assert.False(await permissions.ChangeAsync(new ClaimsPrincipal(), staff.UserName, true));
        Assert.False(await permissions.ChangeAsync(admin, "missing", true));
        Assert.True(await permissions.ChangeAsync(admin, " reviewer ", true));
        var member = new SharingProfile { Issuer = Issuer, Subject = Guid.NewGuid().ToString(), ProfileName = "Applicant" };
        db.Profiles.Add(member);
        await db.SaveChangesAsync();
        var workflow = new VerificationWorkflow(db, TimeProvider.System);
        Assert.Null(await workflow.Submit(member.Id, CheckType.Identity, null, [[1]], () => Task.FromResult(true)));
        var queue = await client.GetStringAsync("/Verification");
        Assert.Contains("Review Identity", queue);
        using var form = new FormUrlEncodedContent([
            new("__RequestVerificationToken", AntiforgeryToken().Match(queue).Groups[1].Value),
            new("id", Guid.NewGuid().ToString()), new("action", "Exit"), new("token", Guid.NewGuid().ToString())
        ]);
        using var response = await client.PostAsync("/Verification?handler=Finish", form);
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        string conflictHtml = await response.Content.ReadAsStringAsync();
        Assert.Contains("<!DOCTYPE html>", conflictHtml, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("class=\"alert alert-error\" role=\"alert\"", conflictHtml);
        Assert.Contains("Review unavailable or changed.", conflictHtml);
        Assert.Contains("href=\"/Verification\"", conflictHtml);
        Assert.True(await permissions.ChangeAsync(admin, staff.UserName, false));
        using var denied = await client.GetAsync("/Verification");
        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
    }

    [Fact]
    public async Task DismissWithoutReasonKeepsTheClaimAndDisplaysTheError()
    {
        await using var db = database.Open();
        var (caseId, _) = await ReportedConversationAsync(db, moderator: true);
        using var host = CreateHost(db);
        using var client = StaffClient(host);
        var path = await ClaimAsync(client, caseId);
        var page = await client.GetStringAsync(path);
        using var form = new FormUrlEncodedContent([
            new("__RequestVerificationToken", AntiforgeryToken().Match(page).Groups[1].Value),
            new("token", Microsoft.AspNetCore.WebUtilities.QueryHelpers.ParseQuery(new Uri(client.BaseAddress!, path).Query)["token"].ToString())
        ]);
        using var response = await client.PostAsync($"/Moderation/Case/{caseId}?handler=Dismiss", form);
        response.EnsureSuccessStatusCode();
        var html = await response.Content.ReadAsStringAsync();
        Assert.Contains("Provide a dismissal reason.", html);
        Assert.Contains("Release claim", html);
    }

    [Fact]
    public async Task CaseShowsReportWithoutContentBeforeOpening()
    {
        await using var db = database.Open();
        var (caseId, _) = await ReportedConversationAsync(db, moderator: true);
        using var host = CreateHost(db);
        using var client = StaffClient(host);

        var page = WebUtility.HtmlDecode(await client.GetStringAsync(await ClaimAsync(client, caseId)));

        Assert.Contains("Conversation case · Conversation about “Ladder”", page);
        Assert.Contains("Subject Member: Dara", page);
        Assert.Contains("Keeps phoning me late at night", page);
        Assert.Contains("<button type=\"submit\">Open conversation for investigation</button>", page);
        Assert.Contains("No Moderator has opened this conversation.", page);
        Assert.DoesNotContain("Can I collect on Saturday?", page);
        Assert.DoesNotContain("Apple tart", page);
        Assert.Contains("Record formal warning", page);
        Assert.Contains("Escalate for suspension", page);
        Assert.Equal(0, await AuditCountAsync(db, caseId, ModerationWorkflow.ConversationViewed));
    }

    [Fact]
    public async Task OpenRevealsMessagesAndTerms()
    {
        await using var db = database.Open();
        var (caseId, exchangeId) = await ReportedConversationAsync(db, moderator: true);
        using var host = CreateHost(db);
        using var client = StaffClient(host);
        var casePath = await ClaimAsync(client, caseId);
        var before = await client.GetStringAsync(casePath);
        var token = casePath[(casePath.IndexOf("token=", StringComparison.Ordinal) + 6)..];

        using var opened = await client.PostAsync($"/Moderation/Case/{caseId}?handler=OpenConversation", new FormUrlEncodedContent(
            [new("__RequestVerificationToken", AntiforgeryToken().Match(before).Groups[1].Value), new("token", token)]));
        Assert.Equal(HttpStatusCode.Redirect, opened.StatusCode);
        Assert.EndsWith("#conversation", opened.Headers.Location!.OriginalString);
        var page = WebUtility.HtmlDecode(await client.GetStringAsync(opened.Headers.Location.OriginalString));

        Assert.DoesNotContain("Open conversation for investigation", page);
        var messages = page.IndexOf("Can I collect on Saturday?", StringComparison.Ordinal);
        Assert.True(messages > 0 && messages < page.IndexOf("Only if you ring me first.", StringComparison.Ordinal));
        Assert.Contains("Listing: “Ladder” · Sharer: Dara · Seeker: Niamh", page);
        Assert.Contains("<strong>Niamh</strong> proposed terms", page);
        Assert.Contains("In return: Apple tart", page);
        Assert.Contains($"{Staff} opened the conversation", page);
        Assert.Equal(1, await AuditCountAsync(db, caseId, ModerationWorkflow.ConversationOpened));
        Assert.Equal(1, await AuditCountAsync(db, caseId, ModerationWorkflow.ConversationViewed));

        // Every later view is recorded too.
        var again = WebUtility.HtmlDecode(await client.GetStringAsync(opened.Headers.Location.OriginalString));
        Assert.Contains($"{Staff} viewed the conversation", again);
        Assert.Equal(2, await AuditCountAsync(db, caseId, ModerationWorkflow.ConversationViewed));
        var audit = await db.ModerationAudits.AsNoTracking()
            .SingleAsync(a => a.CaseId == caseId && a.Action == ModerationWorkflow.ConversationOpened);
        Assert.Equal((Staff, exchangeId.ToString()), (audit.Actor, audit.Detail));
    }

    [Fact]
    public async Task EscalatedConversationReachesAdministrator()
    {
        await using var db = database.Open();
        var (caseId, _) = await ReportedConversationAsync(db, moderator: false);
        var flow = new ModerationWorkflow(db, TimeProvider.System);
        await flow.PermissionAsync("sysadmin", "other-moderator", true);
        var token = (await flow.ClaimCaseAsync("other-moderator", Issuer, caseId))!.ClaimToken;
        Assert.True(await flow.EscalateCaseAsync("other-moderator", Issuer, caseId, token, "Repeated late-night calls"));
        var dara = await db.ModerationCases.Where(c => c.Id == caseId).Select(c => c.SubjectOwnerId).SingleAsync();
        using var host = CreateHost(db);
        using var admin = host.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        var queue = WebUtility.HtmlDecode(await admin.GetStringAsync("/Admin/Suspensions"));
        var member = WebUtility.HtmlDecode(await admin.GetStringAsync($"/Admin/Suspensions/Member/{dara}?caseId={caseId}"));

        Assert.Contains("Repeated late-night calls", queue);
        Assert.Contains($"/Admin/Suspensions/Member/{dara}?caseId={caseId}", queue);
        Assert.Contains("Repeated late-night calls", member);
        // The Administrator decides on the Moderator's note. The conversation itself isn't shown.
        Assert.DoesNotContain("Can I collect on Saturday?", member);
    }

    [Fact]
    public async Task NonModeratorForbidden()
    {
        await using var db = database.Open();
        var (caseId, _) = await ReportedConversationAsync(db, moderator: false);
        using var host = CreateHost(db);
        using var client = StaffClient(host);
        using var anonymous = host.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        anonymous.DefaultRequestHeaders.Add("X-Test-Auth", "anonymous");

        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync($"/Moderation/Case/{caseId}?token={Guid.NewGuid()}")).StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, (await anonymous.GetAsync($"/Moderation/Case/{caseId}?token={Guid.NewGuid()}")).StatusCode);
        Assert.Null(await new ModerationWorkflow(db, TimeProvider.System).ClaimCaseAsync(Staff, Issuer, caseId));
        Assert.False(await new ModerationWorkflow(db, TimeProvider.System).OpenConversationAsync(Staff, Issuer, caseId, Guid.NewGuid()));
        Assert.Equal(0, await AuditCountAsync(db, caseId, ModerationWorkflow.ConversationOpened));
    }
}
