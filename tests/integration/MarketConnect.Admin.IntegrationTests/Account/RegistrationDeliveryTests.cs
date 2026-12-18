using System.Data.Common;
using System.Net;
using System.Net.Mail;
using System.Text.Json;
using AngleSharp.Html.Parser;
using DotNet.Testcontainers.Builders;
using MarketConnect.Admin.Data;
using MarketConnect.Admin.Pages.Account;
using MarketConnect.Admin.Registration;
using MarketConnect.Admin.Tests.Infrastructure;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace MarketConnect.Admin.Tests.Account;

[Collection(Task02SqlServerCollection.Name)]
[Trait("Story", "US-0056")]
public sealed class RegistrationDeliveryTests(Task02SqlServerFactory factory) : IDisposable
{
    private const string RegistrationPath = "/Account/Register";
    private const string Password = "example9!";
    private const string StaffEmail = "admin@sales.local";
    private readonly WebApplicationFactory<Program> _app = factory.WithWebHostBuilder(
        builder => builder.UseSetting("Registration:Enabled", "true"));

    [Fact]
    public async Task Should_ReturnUnavailableWithoutCreatingAccount_When_IdentityRejectsTheMember()
    {
        string email = NewEmail();
        await using var scope = _app.Services.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var validator = new Mock<IUserValidator<ApplicationUser>>();
        validator.Setup(v => v.ValidateAsync(users, It.Is<ApplicationUser>(u => u.Email == email)))
            .ReturnsAsync(IdentityResult.Failed(new IdentityError { Code = "Rejected" }));
        users.UserValidators.Add(validator.Object);

        var page = await RegisterMemberAsync(scope.ServiceProvider, email);

        validator.VerifyAll();
        Assert.True(page.RegistrationUnavailable);
        Assert.Equal(503, page.Response.StatusCode);
        await using var check = _app.Services.CreateAsyncScope();
        var db = check.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        Assert.False(await db.Users.AnyAsync(u => u.Email == email));
        Assert.False(await db.RegistrationMail.AnyAsync(m => m.Recipient == email));
    }

    [Fact]
    public async Task Should_ReuseCommittedIntent_When_RegistrationLosesCommitAcknowledgement()
    {
        string email = NewEmail();
        var failure = new LostCommitAcknowledgement(email);
        await using var retryHost = _app.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            services.AddScoped(_ => new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
                .UseSqlServer(factory.IdentityConnectionString, sql => sql.EnableRetryOnFailure())
                .AddInterceptors(failure).Options))));
        await using var scope = retryHost.Services.CreateAsyncScope();

        var page = await RegisterMemberAsync(scope.ServiceProvider, $"  {email}  ");

        Assert.True(failure.Triggered);
        Assert.True(page.RegistrationAccepted);
        await using var check = _app.Services.CreateAsyncScope();
        var db = check.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        Assert.Equal(email, await db.Users.Where(u => u.Email == email).Select(u => u.Email).SingleAsync());
        var mail = await db.RegistrationMail.SingleAsync(m => m.Recipient == email);
        Assert.Equal(RegistrationMailKind.Confirmation, mail.Kind);
    }

    private static async Task<RegisterModel> RegisterMemberAsync(IServiceProvider services, string email)
    {
        var page = ActivatorUtilities.CreateInstance<RegisterModel>(services);
        page.PageContext = new PageContext { HttpContext = new DefaultHttpContext { RequestServices = services } };
        page.Input.FullName = "Test Member";
        page.Input.ProfileName = "Gardener";
        page.Input.Email = email;
        page.Input.Password = Password;
        page.Input.ConfirmPassword = Password;
        page.Input.PrivacyConsent = true;
        page.Input.IsAdult = true;
        await page.OnPostAsync(CancellationToken.None);
        return page;
    }

    private sealed class LostCommitAcknowledgement(string email) : DbTransactionInterceptor
    {
        public bool Triggered { get; private set; }

        public override Task TransactionCommittedAsync(DbTransaction transaction, TransactionEndEventData eventData,
            CancellationToken cancellationToken = default)
        {
            if (!Triggered && eventData.Context!.ChangeTracker.Entries<RegistrationMail>().Any(e => e.Entity.Recipient == email))
            {
                Triggered = true;
                throw new TimeoutException("Commit succeeded but the caller did not receive confirmation.");
            }

            return Task.CompletedTask;
        }
    }

    [Fact]
    [Trait("AC", "AC-2")]
    [Trait("AC", "AC-4")]
    [Trait("AC", "AC-5")]
    public async Task NewUnconfirmedConfirmedAndStaffSubmissionsShareTheSameResponse()
    {
        string email = NewEmail();
        using HttpResponseMessage initial = await SubmitAsync(email, "GardenSarah");
        string neutral = await AssertAcceptedAsync(initial);

        await using AsyncServiceScope scope = _app.Services.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        ApplicationUser member = Assert.IsType<ApplicationUser>(await users.FindByEmailAsync(email));
        Assert.False(member.EmailConfirmed);
        Assert.Equal("GardenSarah", member.ProfileNameSeed);
        Assert.Equal("m1-preview-v1", member.RegistrationNoticeVersion);
        Assert.NotNull(member.RegistrationConsentUtc);
        Assert.True(await users.CheckPasswordAsync(member, Password));
        var signIn = scope.ServiceProvider.GetRequiredService<SignInManager<ApplicationUser>>();
        Assert.False(await signIn.CanSignInAsync(member));
        string? passwordHash = member.PasswordHash;
        string? securityStamp = member.SecurityStamp;

        using HttpResponseMessage duplicate = await SubmitAsync(email.ToUpperInvariant(), "Replacement");
        Assert.Equal(neutral, await AssertAcceptedAsync(duplicate));
        await db.Entry(member).ReloadAsync();
        Assert.Equal(passwordHash, member.PasswordHash);
        Assert.Equal(securityStamp, member.SecurityStamp);
        Assert.Equal("GardenSarah", member.ProfileNameSeed);
        Assert.Equal("Sarah Jane Murphy", member.FullName);

        member.EmailConfirmed = true;
        await db.SaveChangesAsync();
        using HttpResponseMessage confirmed = await SubmitAsync(email, "Replacement");
        Assert.Equal(neutral, await AssertAcceptedAsync(confirmed));
        Assert.Equal(
            new[] { RegistrationMailKind.Confirmation, RegistrationMailKind.ConfirmationReminder, RegistrationMailKind.AccountRecovery }
                .Order(),
            (await db.RegistrationMail.Where(mail => mail.Recipient == email).Select(mail => mail.Kind).ToListAsync()).Order());

        ApplicationUser staff = Assert.IsType<ApplicationUser>(await users.FindByEmailAsync(StaffEmail));
        Assert.True(await signIn.CanSignInAsync(staff));
        Assert.True(await users.CheckPasswordAsync(staff, "Password123!"));
        Assert.False((await new PasswordValidator<ApplicationUser>().ValidateAsync(users, staff, Password)).Succeeded);
        string? staffHash = staff.PasswordHash;
        using HttpResponseMessage staffDuplicate = await SubmitAsync(StaffEmail.ToUpperInvariant(), "Replacement");
        Assert.Equal(neutral, await AssertAcceptedAsync(staffDuplicate));
        await db.Entry(staff).ReloadAsync();
        Assert.Equal(staffHash, staff.PasswordHash);
        Assert.Null(staff.ProfileNameSeed);
        Assert.Contains(await db.RegistrationMail.Where(mail => mail.Recipient == StaffEmail).ToListAsync(),
            mail => mail.Recipient == StaffEmail && mail.Kind == RegistrationMailKind.StaffAccountRecovery);
    }

    [Fact]
    [Trait("AC", "AC-5")]
    public async Task ConcurrentEquivalentRequestsCreateOneAccountAndOneConfirmationIntent()
    {
        string email = NewEmail();
        HttpResponseMessage[] results = await Task.WhenAll(SubmitAsync(email, "First"),
            SubmitAsync(email.ToUpperInvariant(), "Second"));
        foreach (HttpResponseMessage result in results)
        {
            using (result)
                await AssertAcceptedAsync(result);
        }

        await using AsyncServiceScope scope = _app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        string normalizedEmail = email.ToUpperInvariant();
        ApplicationUser member = Assert.Single(await db.Users.Where(user => user.NormalizedEmail == normalizedEmail).ToListAsync());
        var intents = await db.RegistrationMail.Where(mail => mail.Recipient == member.Email).ToListAsync();
        Assert.Single(intents, mail => mail.Kind == RegistrationMailKind.Confirmation);
        Assert.Single(intents, mail => mail.Kind == RegistrationMailKind.ConfirmationReminder);
        Assert.All(intents, mail => Assert.Equal(member.Email, mail.Recipient));

        db.Users.Add(new ApplicationUser { UserName = "duplicate-index-proof", NormalizedEmail = normalizedEmail });
        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
    }

    [Fact]
    [Trait("AC", "AC-2")]
    [Trait("AC", "AC-17")]
    public async Task MissingConsentAndFailedQueueInsertLeaveNoAccountOrMail()
    {
        string email = "registration-rollback@example.test";
        await using AsyncServiceScope scope = _app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        using HttpResponseMessage missingConsent = await SubmitAsync(email, "Sarah", consent: false);
        Assert.Equal(HttpStatusCode.OK, missingConsent.StatusCode);
        Assert.Contains("Agree to the privacy notice", await missingConsent.Content.ReadAsStringAsync());
        Assert.False(await db.Users.AnyAsync(user => user.Email == email));
        Assert.False(await db.RegistrationMail.AnyAsync(mail => mail.Recipient == email));

        await db.Database.ExecuteSqlRawAsync("""
            ALTER TABLE RegistrationMail ADD CONSTRAINT CK_RegistrationMail_TestRollback
                CHECK (Recipient <> 'registration-rollback@example.test')
            """);
        try
        {
            using HttpResponseMessage failed = await SubmitAsync(email, "Sarah");
            Assert.Equal(HttpStatusCode.ServiceUnavailable, failed.StatusCode);
            Assert.Contains("temporarily unavailable", await failed.Content.ReadAsStringAsync());
            Assert.False(await db.Users.AnyAsync(user => user.Email == email));
            Assert.False(await db.RegistrationMail.AnyAsync(mail => mail.Recipient == email));
        }
        finally
        {
            await db.Database.ExecuteSqlRawAsync(
                "ALTER TABLE RegistrationMail DROP CONSTRAINT CK_RegistrationMail_TestRollback");
        }

        using HttpResponseMessage retry = await SubmitAsync(email, "Sarah");
        await AssertAcceptedAsync(retry);
    }

    [Fact]
    [Trait("AC", "AC-17")]
    public async Task DeliveryRetriesTheSameIntentWithoutChangingTheAccount()
    {
        string email = NewEmail();
        using HttpResponseMessage response = await SubmitAsync(email, "Sarah");
        await AssertAcceptedAsync(response);

        await using AsyncServiceScope scope = _app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        ApplicationUser member = await db.Users.AsNoTracking().SingleAsync(user => user.Email == email);
        RegistrationMail intent = await db.RegistrationMail.AsNoTracking().SingleAsync(mail => mail.Recipient == email);
        var clock = new TestClock(DateTimeOffset.UtcNow);
        var sender = new CapturingSender(intent.Id);
        var delivery = new RegistrationMailDelivery(db, sender, clock, NullLogger<RegistrationMailDelivery>.Instance);
        while (await delivery.DeliverNextAsync(CancellationToken.None))
        {
        }

        Assert.Equal(new[] { intent.Id }, sender.Captured);
        Assert.Null(await db.RegistrationMail.Where(mail => mail.Id == intent.Id).Select(mail => mail.DeliveredUtc).SingleAsync());

        clock.Now = clock.Now.AddMinutes(2);
        Assert.True(await delivery.DeliverNextAsync(CancellationToken.None));
        Assert.Equal(new[] { intent.Id, intent.Id }, sender.Captured);
        Assert.NotNull(await db.RegistrationMail.Where(mail => mail.Id == intent.Id).Select(mail => mail.DeliveredUtc).SingleAsync());
        Assert.Equal(member.SecurityStamp, await db.Users.Where(user => user.Email == email).Select(user => user.SecurityStamp).SingleAsync());
    }

    [Fact]
    [Trait("AC", "AC-4")]
    [Trait("AC", "AC-5")]
    public async Task LocalInboxCapturesDistinctInstructionsForTheRegisteredAddress()
    {
        await using var container = new ContainerBuilder("axllent/mailpit:v1.27")
            .WithPortBinding(1025, true)
            .WithPortBinding(8025, true)
            .WithWaitStrategy(Wait.ForUnixContainer().UntilInternalTcpPortIsAvailable(1025))
            .Build();
        await container.StartAsync();
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Registration:MailEndpoint"] = $"tcp://localhost:{container.GetMappedPublicPort(1025)}"
        }).Build();
        var sender = new LocalRegistrationMailSender(config);
        const string recipient = "registered@example.test";
        string[] subjects =
        [
            "Confirm your MarketConnect email",
            "Your MarketConnect confirmation email",
            "MarketConnect account help"
        ];
        foreach (RegistrationMailKind kind in new[]
                 {
                     RegistrationMailKind.Confirmation, RegistrationMailKind.ConfirmationReminder,
                     RegistrationMailKind.StaffAccountRecovery
                 })
        {
            await sender.SendAsync(new RegistrationMail { Id = Guid.NewGuid(), Recipient = recipient, Kind = kind },
                CancellationToken.None);
        }

        using var inbox = new HttpClient();
        string json = await inbox.GetStringAsync($"http://localhost:{container.GetMappedPublicPort(8025)}/api/v1/messages");
        using JsonDocument document = JsonDocument.Parse(json);
        JsonElement[] messages = document.RootElement.GetProperty("messages").EnumerateArray().ToArray();
        Assert.Equal(subjects.Order(), messages.Select(mail => mail.GetProperty("Subject").GetString()).Order());
        Assert.All(messages, mail => Assert.Equal(recipient,
            Assert.Single(mail.GetProperty("To").EnumerateArray()).GetProperty("Address").GetString()));
    }

    [Fact]
    [Trait("AC", "AC-6")]
    [Trait("AC", "AC-7")]
    [Trait("AC", "AC-8")]
    public async Task OnlyNewestLinkCanConfirmAndConfirmationNeverSignsIn()
    {
        string email = NewEmail();
        using var created = await SubmitAsync(email, "GardenSarah");
        await AssertAcceptedAsync(created);
        await using var scope = _app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var first = await db.RegistrationMail.SingleAsync(mail => mail.Recipient == email);
        var clock = new TestClock(first.NextAttemptUtc.AddHours(24));
        var access = ActivatorUtilities.CreateInstance<MemberAccess>(scope.ServiceProvider, clock);
        Assert.Equal(ConfirmationResult.Expired, await access.ConfirmAsync(first.ConfirmationToken, default));
        Assert.Equal(ConfirmationResult.Invalid, await access.ConfirmAsync("broken", default));
        Assert.Equal(PasswordResult.Failed, await access.CheckAsync(email, "wrong", true, default));
        Assert.Single(await db.RegistrationMail.Where(m => m.Recipient == email).ToListAsync());
        async Task Resend()
        {
            await using var other = _app.Services.CreateAsyncScope();
            var service = other.ServiceProvider.GetRequiredService<MemberAccess>();
            Assert.Equal(PasswordResult.Sent, await service.CheckAsync(email, Password, true, default));
        }
        await Task.WhenAll(Resend(), Resend());
        var current = await db.Users.AsNoTracking().SingleAsync(u => u.Email == email);
        var messages = await db.RegistrationMail.Where(m => m.Recipient == email).ToListAsync();
        Assert.Equal(3, messages.Count);
        foreach (var old in messages.Where(m => m.Id != current.ConfirmationGeneration))
            Assert.Equal(ConfirmationResult.Invalid, await access.ConfirmAsync(old.ConfirmationToken, default));

        var active = messages.Single(m => m.Id == current.ConfirmationGeneration);
        using var browser = _app.CreateClient(new WebApplicationFactoryClientOptions
            { BaseAddress = new Uri("https://localhost"), AllowAutoRedirect = false });
        string path = "/Account/ConfirmEmail?code=" + active.ConfirmationToken;
        using var confirmed = await browser.GetAsync(path);
        string confirmedHtml = await confirmed.Content.ReadAsStringAsync();
        Assert.Contains("has been confirmed", confirmedHtml);
        Assert.Contains("href=\"https://localhost:5010/\"", confirmedHtml);
        Assert.False(confirmed.Headers.Contains("Set-Cookie"));
        Assert.Contains("Already confirmed", await browser.GetStringAsync(path));
    }

    [Fact]
    [Trait("AC", "AC-7")]
    public async Task ASecondBeforeExpiryOnlyOneConcurrentConfirmationSucceeds()
    {
        string email = NewEmail();
        using var response = await SubmitAsync(email, "Sarah");
        await AssertAcceptedAsync(response);
        async Task<ConfirmationResult> Confirm()
        {
            await using var scope = _app.Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var mail = await db.RegistrationMail.SingleAsync(m => m.Recipient == email);
            var clock = new TestClock(mail.NextAttemptUtc.AddHours(24).AddSeconds(-1));
            var access = ActivatorUtilities.CreateInstance<MemberAccess>(scope.ServiceProvider, clock);
            return await access.ConfirmAsync(mail.ConfirmationToken, default);
        }
        var results = await Task.WhenAll(Confirm(), Confirm());
        Assert.Contains(ConfirmationResult.Confirmed, results);
        Assert.Contains(ConfirmationResult.AlreadyConfirmed, results);
    }

    [Fact, Trait("AC", "AC-10"), Trait("AC", "AC-9")]
    public async Task ResendAndLoginShareOneLockoutAndSuccessfulProofResetsFailures()
    {
        string email = NewEmail();
        using var response = await SubmitAsync(email, "Sarah");
        await AssertAcceptedAsync(response);
        await using var scope = _app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var clock = new TestClock(DateTimeOffset.UtcNow);
        var access = ActivatorUtilities.CreateInstance<MemberAccess>(scope.ServiceProvider, clock);
        Assert.Equal(PasswordResult.Failed, await access.CheckAsync(email, "wrong", true, default));
        Assert.Equal(PasswordResult.NeedsConfirmation, await access.CheckAsync(email, Password, false, default));
        var mail = await db.RegistrationMail.SingleAsync(m => m.Recipient == email);
        Assert.Equal(ConfirmationResult.Confirmed, await access.ConfirmAsync(mail.ConfirmationToken, default));
        for (int i = 0; i < 5; i++)
            Assert.Equal(PasswordResult.Failed, await access.CheckAsync(email, "wrong", i % 2 == 0, default));
        Assert.Equal(PasswordResult.Failed, await access.CheckAsync(email, Password, false, default));
        Assert.Single(await db.RegistrationMail.Where(m => m.Recipient == email && m.Kind == RegistrationMailKind.Lockout).ToListAsync());
        clock.Now = clock.Now.AddMinutes(15);
        Assert.Equal(PasswordResult.Accepted, await access.CheckAsync(email, Password, false, default));
        Assert.Equal(PasswordResult.Failed, await access.CheckAsync(StaffEmail, "Password123!", false, default));
    }

    private async Task<HttpResponseMessage> SubmitAsync(string email, string profileName, bool consent = true)
    {
        using HttpClient client = _app.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
            AllowAutoRedirect = false
        });
        string html = await client.GetStringAsync(RegistrationPath);
        var page = await new HtmlParser().ParseDocumentAsync(html);
        string token = page.QuerySelector("input[name=__RequestVerificationToken]")!.GetAttribute("value")!;
        using var form = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = token,
            ["Input.FullName"] = "Sarah Jane Murphy",
            ["Input.ProfileName"] = profileName,
            ["Input.Email"] = email,
            ["Input.Password"] = Password,
            ["Input.ConfirmPassword"] = Password,
            ["Input.PrivacyConsent"] = consent.ToString(),
            ["Input.IsAdult"] = "true"
        });
        return await client.PostAsync(RegistrationPath, form);
    }

    private static async Task<string> AssertAcceptedAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Null(response.Headers.Location);
        Assert.False(response.Headers.Contains("Set-Cookie"));
        string body = await response.Content.ReadAsStringAsync();
        Assert.Contains("Check your email for next steps.", body);
        Assert.DoesNotContain("sarah", body, StringComparison.OrdinalIgnoreCase);
        return body;
    }

    private static string NewEmail() => $"registration-{Guid.NewGuid():N}@example.test";

    public void Dispose() => _app.Dispose();

    private sealed class TestClock(DateTimeOffset now) : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = now;
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private sealed class CapturingSender(Guid target) : IRegistrationMailSender
    {
        public List<Guid> Captured { get; } = [];

        public Task SendAsync(RegistrationMail mail, CancellationToken cancellationToken)
        {
            if (mail.Id == target)
            {
                Captured.Add(mail.Id);
                if (Captured.Count == 1)
                    throw new SmtpException("Simulated delivery failure");
            }

            return Task.CompletedTask;
        }
    }
}
