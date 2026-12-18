using System.Net;
using System.Security.Claims;
using AngleSharp.Html.Parser;
using MarketConnect.Admin.Tests.Infrastructure;
using MarketConnect.Data;
using MarketConnect.Domain;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace MarketConnect.Admin.Tests.Moderation;

[Trait("Story", "US-0060")]
public sealed class SuspensionAdministrationTests(AdminWebFactory factory, ModeratorDatabaseFixture database)
    : IClassFixture<AdminWebFactory>, IClassFixture<ModeratorDatabaseFixture>
{
    private const string Issuer = "https://identity.test";

    private WebApplicationFactory<Program> CreateHost(MarketConnectDbContext db) =>
        factory.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("ConnectionStrings:MarketConnectDb", db.Database.GetConnectionString());
            builder.UseSetting("Registration:Authority", Issuer);
            // AdminWebFactory's TestScheme issues NameIdentifier in place of Duende's sub.
            builder.ConfigureTestServices(services => services.PostConfigure<IdentityOptions>(o =>
                o.ClaimsIdentity.UserIdClaimType = ClaimTypes.NameIdentifier));
        });


    [Fact, Trait("AC", "AC-12"), Trait("AC", "AC-9"), Trait("AC", "AC-10"), Trait("AC", "AC-8")]
    public async Task AdminOnlyQueueLookupSuspensionAndReinstatementKeepHistory()
    {
        await using var db = database.Open();
        var member = new SharingProfile { Issuer = Issuer, Subject = "member", ProfileName = "Dara" };
        var admin = new SharingProfile { Issuer = Issuer, Subject = "admin-test-id", ProfileName = "Conor" };
        db.AddRange(member, admin);
        await db.SaveChangesAsync();
        var flow = new ModerationWorkflow(db, TimeProvider.System);
        await flow.PermissionAsync("other-admin", "admin-test-id", true);

        using var host = CreateHost(db);
        var options = new WebApplicationFactoryClientOptions { AllowAutoRedirect = false };
        using var moderator = host.CreateClient(options);
        moderator.DefaultRequestHeaders.Add("X-Test-Auth", "non-admin");
        const string root = "/Admin/Suspensions";
        string path = $"{root}/Member/{member.Id}";
        foreach (var route in new[] { root, path, $"{root}/History" })
        {
            var denied = await moderator.GetAsync(route);
            Assert.Equal("/Account/AccessDenied", denied.Headers.Location?.OriginalString);
        }
        var forbidden = await moderator.PostAsync(path, null);
        Assert.Equal("/Account/AccessDenied", forbidden.Headers.Location?.OriginalString);

        using var client = host.CreateClient(options);
        string search = await client.GetStringAsync($"{root}?search=Dara");
        Assert.Contains("No escalations", search);
        Assert.Contains(path, search);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"{root}/Member/{admin.Id}")).StatusCode);
        var parser = new HtmlParser();
        var page = await parser.ParseDocumentAsync(await client.GetStringAsync(path));
        var form = new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = page.QuerySelector("main input[name=__RequestVerificationToken]")!.GetAttribute("value")!,
            ["decision"] = "suspend", ["Reason"] = "  "
        };
        var invalid = await client.PostAsync(path, new FormUrlEncodedContent(form));
        Assert.Contains("Enter a reason", await invalid.Content.ReadAsStringAsync());
        form["Reason"] = "Harassment";
        var self = await client.PostAsync($"{root}/Member/{admin.Id}", new FormUrlEncodedContent(form));
        Assert.Equal(HttpStatusCode.Conflict, self.StatusCode);
        var selfDoc = await parser.ParseDocumentAsync(await self.Content.ReadAsStringAsync());
        Assert.NotNull(selfDoc.QuerySelector("main"));
        var selfAlert = selfDoc.QuerySelector("main .alert.alert-error[role='alert']");
        Assert.NotNull(selfAlert);
        Assert.Contains("no longer available", selfAlert.TextContent);
        Assert.NotNull(selfDoc.QuerySelector("main a[href='/Admin/Suspensions']"));
        var saved = await client.PostAsync(path, new FormUrlEncodedContent(form));
        Assert.Equal(HttpStatusCode.Redirect, saved.StatusCode);
        Assert.True(await db.Profiles.AnyAsync(m => m.Id == member.Id && m.Suspended));
        Assert.Contains("Suspended", await client.GetStringAsync($"{root}?search={member.Id}"));
        Assert.Contains("Direct suspension", await client.GetStringAsync($"{root}/History"));
        Assert.Contains("Suspended", await client.GetStringAsync($"{root}?search={member.Id}"));
        Assert.Contains("Direct suspension", await client.GetStringAsync($"{root}/History"));
        page = await parser.ParseDocumentAsync(await client.GetStringAsync(path));
        form["decision"] = "reinstate";
        form["suspensionId"] = page.QuerySelector("input[name=suspensionId]")!.GetAttribute("value")!;
        form["Reason"] = "Review complete";
        var restored = await client.PostAsync(path, new FormUrlEncodedContent(form));
        Assert.Equal(HttpStatusCode.Redirect, restored.StatusCode);
        string history = await client.GetStringAsync($"{root}/History?id={member.Id}");
        Assert.Contains("Review complete", history);
        Assert.Contains("Harassment", history);
        Assert.Contains("Retain until", history);
        Assert.False(await db.Profiles.AnyAsync(m => m.Id == member.Id && m.Suspended));
        Assert.Contains("No matching Members", await client.GetStringAsync($"{root}?search={admin.Id}"));
        Assert.Contains("No matching Members", await client.GetStringAsync($"{root}?search={admin.Id}"));
    }

    [Fact, Trait("AC", "AC-12")]
    public async Task ServiceRejectsModeratorMissingIdentityAndInvalidActionsEvenWithoutPagePolicy()
    {
        await using var db = database.Open();
        var target = new SharingProfile { Issuer = Issuer, Subject = "target", ProfileName = "Member" };
        db.Add(target);
        await db.SaveChangesAsync();
        await new ModerationWorkflow(db, TimeProvider.System).PermissionAsync("admin", "moderator", true);
        using var host = CreateHost(db);
        using var scope = host.Services.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<SuspensionAdministration>();
        var role = new Claim(ClaimTypes.Role, Config.SysAdminRole);
        var moderator = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, "moderator")], "test"));
        var missingId = new ClaimsPrincipal(new ClaimsIdentity([role], "test"));
        foreach (var actor in new[] { moderator, missingId })
        {
            Assert.False(await service.Members(actor).AnyAsync());
            Assert.False(await service.DecideAsync(actor, target.Id, null, null, "suspend", "Denied", default));
        }
        var admin = new ClaimsPrincipal(new ClaimsIdentity([role, new Claim(ClaimTypes.NameIdentifier, "admin")], "test"));
        Assert.False(await service.DecideAsync(admin, target.Id, null, null, "warn", "Missing case", default));
        Assert.False(await service.DecideAsync(admin, target.Id, null, Guid.NewGuid(), "suspend", "Mixed actions", default));
        Assert.False(await db.Profiles.AnyAsync(p => p.Id == target.Id && p.Suspended));
        Assert.False(await db.MemberSuspensions.AnyAsync(s => s.MemberProfileId == target.Id));
    }

    [Theory, Trait("AC", "AC-7"), Trait("AC", "AC-9")]
    [InlineData("warn", ModerationCaseState.UpheldWarned)]
    [InlineData("return", ModerationCaseState.Open)]
    [InlineData("suspend", ModerationCaseState.UpheldSuspended)]
    public async Task EscalationFormBindsCaseAndRejectsDuplicateOutcome(string decision, ModerationCaseState expected)
    {
        await using var db = database.Open();
        var member = new SharingProfile { Issuer = Issuer, Subject = decision, ProfileName = "Member " + decision };
        var item = new ModerationCase
        {
            SubjectKind = ReportSubjectKind.Profile, SubjectId = member.Id, SubjectOwnerId = member.Id,
            State = ModerationCaseState.Escalated, EscalationNote = "Check repeat incidents"
        };
        db.AddRange(member, item);
        await db.SaveChangesAsync();
        using var host = CreateHost(db);
        using var client = host.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var parser = new HtmlParser();
        var queue = await parser.ParseDocumentAsync(await client.GetStringAsync("/Admin/Suspensions"));
        string path = queue.QuerySelector($"main article a[href*='{item.Id}']")!.GetAttribute("href")!;
        var page = await parser.ParseDocumentAsync(await client.GetStringAsync(path));
        Assert.Contains("Check repeat incidents", page.Body!.TextContent);
        var form = new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = page.QuerySelector("main input[name=__RequestVerificationToken]")!.GetAttribute("value")!,
            ["caseId"] = page.QuerySelector("input[name=caseId]")!.GetAttribute("value")!,
            ["decision"] = decision, ["Reason"] = "Review outcome"
        };
        Assert.Equal(HttpStatusCode.Redirect, (await client.PostAsync(path, new FormUrlEncodedContent(form))).StatusCode);
        var duplicate = await client.PostAsync(path, new FormUrlEncodedContent(form));
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        var duplicateDoc = await parser.ParseDocumentAsync(await duplicate.Content.ReadAsStringAsync());
        Assert.NotNull(duplicateDoc.QuerySelector("main"));
        var duplicateAlert = duplicateDoc.QuerySelector("main .alert.alert-error[role='alert']");
        Assert.NotNull(duplicateAlert);
        Assert.Contains("no longer available", duplicateAlert.TextContent);
        Assert.NotNull(duplicateDoc.QuerySelector("main a[href='/Admin/Suspensions']"));
        Assert.True(await db.ModerationCases.AnyAsync(c => c.Id == item.Id && c.State == expected));
        Assert.Equal(decision == "suspend", await db.MemberSuspensions.AnyAsync(s => s.CaseId == item.Id));
        if (decision == "return")
        {
            var workflow = new ModerationWorkflow(db, TimeProvider.System);
            await workflow.PermissionAsync("other-admin", "admin-test-id", true);
            var claim = await workflow.ClaimCaseAsync("admin-test-id", Issuer, item.Id);
            string review = await client.GetStringAsync($"/Moderation/Case/{item.Id}?token={claim!.ClaimToken}");
            Assert.Contains("Returned by Administrator", review);
            Assert.Contains("Review outcome", review);
        }
    }
}
