using System.Data.Common;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using AngleSharp.Dom;
using AngleSharp.Html.Parser;
using Duende.IdentityServer;
using Duende.IdentityServer.EntityFramework.DbContexts;
using Duende.IdentityServer.EntityFramework.Mappers;
using Duende.IdentityServer.Models;
using MarketConnect.Admin.Data;
using MarketConnect.Admin.Registration;
using MarketConnect.Admin.Services.Users;
using MarketConnect.Admin.Tests.Infrastructure;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace MarketConnect.Admin.Tests.Account;

[Collection(Task02SqlServerCollection.Name)]
[Trait("Story", "US-0057")]
public sealed class MemberSessionIssuanceTests(Task02SqlServerFactory factory) : IAsyncLifetime
{
    private const string MemberPassword = "Example9!";
    private const string MemberClientSecret = "member-session-test-secret";
    private const string RedirectUri = "https://localhost:5010/signin-oidc";

    private readonly WebApplicationFactory<Program> _app = factory.WithWebHostBuilder(builder =>
    {
        builder.UseSetting("Registration:Enabled", "true");
        builder.UseSetting("Clients:MemberUri", "https://localhost:5010");
        builder.UseSetting("Clients:MemberSecret", MemberClientSecret);
    });

    [Theory]
    [Trait("AC", "AC-3")]
    [InlineData(false, "no")]
    [InlineData(true, "yes")]
    public async Task MemberLoginBindsSessionVersionAndLeavesStaffPolicyUnchanged(bool rememberMe, string expectedRemember)
    {
        string email = NewEmail("s1");
        ApplicationUser member = await CreateConfirmedMemberAsync(email, "GardenAda");
        Assert.NotNull(member.SessionVersion);
        string expectedVersion = member.SessionVersion!.Value.ToString("N");

        using HttpClient memberClient = CreateCookieClient();
        (string code, string verifier) = await AuthorizeViaMemberLoginAsync(memberClient, email, MemberPassword, rememberMe);
        using JsonDocument tokens = await ExchangeCodeAsync(memberClient, code, verifier);
        string idToken = tokens.RootElement.GetProperty("id_token").GetString()!;
        using JsonDocument payload = DecodeJwtPayload(idToken);

        Assert.Equal(member.Id, payload.RootElement.GetProperty("sub").GetString());
        Assert.Equal(expectedVersion, payload.RootElement.GetProperty(MemberClient.SessionVersionClaim).GetString());
        Assert.Equal(expectedRemember, payload.RootElement.GetProperty("member_remember").GetString());

        using HttpClient staffClient = CreateCookieClient();
        await SignInStaffAsync(staffClient, "admin@sales.local", "Password123!");
        using HttpResponseMessage adminPage = await staffClient.GetAsync("/Admin");
        Assert.Equal(HttpStatusCode.OK, adminPage.StatusCode);
    }

    [Fact]
    [Trait("AC", "AC-3")]
    public async Task RotationInvalidatesAdminCookiePersistedGrantsAndPreviousVersionOnlyForTargetMember()
    {
        ApplicationUser ada = await CreateConfirmedMemberAsync(NewEmail("ada"), "AdaMember");
        ApplicationUser bea = await CreateConfirmedMemberAsync(NewEmail("bea"), "BeaMember");

        using HttpClient adaClient = CreateCookieClient();
        using HttpClient beaClient = CreateCookieClient();

        (string? adaCode, _) = await AuthorizeViaMemberLoginAsync(adaClient, ada.Email!, MemberPassword, rememberMe: true);
        (string? beaCode, _) = await AuthorizeViaMemberLoginAsync(beaClient, bea.Email!, MemberPassword, rememberMe: false);
        Assert.False(string.IsNullOrEmpty(adaCode));
        Assert.False(string.IsNullOrEmpty(beaCode));

        // Silent authorize works before rotation because the Identity cookie is active.
        (string? preRotateSilentCode, _) = await TrySilentAuthorizeAsync(adaClient);
        Assert.False(string.IsNullOrEmpty(preRotateSilentCode));

        Guid? adaVersionBefore;
        string? adaStampBefore;
        Guid? beaVersionBefore;
        await using (AsyncServiceScope scope = _app.Services.CreateAsyncScope())
        {
            var identityDb = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var operationalDb = scope.ServiceProvider.GetRequiredService<PersistedGrantDbContext>();
            ApplicationUser adaRow = await identityDb.Users.AsNoTracking().SingleAsync(u => u.Id == ada.Id);
            ApplicationUser beaRow = await identityDb.Users.AsNoTracking().SingleAsync(u => u.Id == bea.Id);
            adaVersionBefore = adaRow.SessionVersion;
            adaStampBefore = adaRow.SecurityStamp;
            beaVersionBefore = beaRow.SessionVersion;

            Assert.NotEmpty(await operationalDb.PersistedGrants
                .Where(g => g.SubjectId == ada.Id && g.ClientId == MemberClient.Id)
                .ToListAsync());
            Assert.NotEmpty(await operationalDb.PersistedGrants
                .Where(g => g.SubjectId == bea.Id && g.ClientId == MemberClient.Id)
                .ToListAsync());

            var access = scope.ServiceProvider.GetRequiredService<MemberAccess>();
            Guid? rotated = await access.RotateSessionAsync(ada.Id, CancellationToken.None);
            Assert.NotNull(rotated);
            Assert.NotEqual(adaVersionBefore, rotated);
        }

        string issuer = await GetIssuerAsync();

        await using (AsyncServiceScope scope = _app.Services.CreateAsyncScope())
        {
            var identityDb = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var operationalDb = scope.ServiceProvider.GetRequiredService<PersistedGrantDbContext>();
            var access = scope.ServiceProvider.GetRequiredService<MemberAccess>();

            ApplicationUser adaAfter = await identityDb.Users.AsNoTracking().SingleAsync(u => u.Id == ada.Id);
            ApplicationUser beaAfter = await identityDb.Users.AsNoTracking().SingleAsync(u => u.Id == bea.Id);

            Assert.NotEqual(adaVersionBefore, adaAfter.SessionVersion);
            Assert.NotEqual(adaStampBefore, adaAfter.SecurityStamp);
            Assert.Equal(beaVersionBefore, beaAfter.SessionVersion);

            Assert.Empty(await operationalDb.PersistedGrants
                .Where(g => g.SubjectId == ada.Id && g.ClientId == MemberClient.Id)
                .ToListAsync());
            Assert.NotEmpty(await operationalDb.PersistedGrants
                .Where(g => g.SubjectId == bea.Id && g.ClientId == MemberClient.Id)
                .ToListAsync());

            Assert.False(await access.IsSessionActiveAsync(
                issuer, issuer, ada.Id, adaVersionBefore?.ToString("N"), CancellationToken.None));
            Assert.True(await access.IsSessionActiveAsync(
                issuer, issuer, ada.Id, adaAfter.SessionVersion?.ToString("N"), CancellationToken.None));
            Assert.True(await access.IsSessionActiveAsync(
                issuer, issuer, bea.Id, beaAfter.SessionVersion?.ToString("N"), CancellationToken.None));
        }

        // Ada's Admin cookie is rejected on the next authorize request; Bea's still succeeds.
        (string? postRotateSilentCode, string? error) = await TrySilentAuthorizeAsync(adaClient);
        Assert.True(string.IsNullOrEmpty(postRotateSilentCode));
        Assert.Equal("login_required", error);

        (string? beaSilentCode, string? beaError) = await TrySilentAuthorizeAsync(beaClient);
        Assert.False(string.IsNullOrEmpty(beaSilentCode));
        Assert.Null(beaError);

        // Ada can sign in again and receive the rotated version.
        using HttpClient freshAdaClient = CreateCookieClient();
        (string freshCode, string freshVerifier) = await AuthorizeViaMemberLoginAsync(
            freshAdaClient, ada.Email!, MemberPassword, rememberMe: false);
        using JsonDocument freshTokens = await ExchangeCodeAsync(freshAdaClient, freshCode, freshVerifier);
        using JsonDocument freshPayload = DecodeJwtPayload(freshTokens.RootElement.GetProperty("id_token").GetString()!);

        await using AsyncServiceScope verifyScope = _app.Services.CreateAsyncScope();
        var verifyDb = verifyScope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        Guid currentVersion = (await verifyDb.Users.AsNoTracking().SingleAsync(u => u.Id == ada.Id)).SessionVersion!.Value;
        Assert.Equal(currentVersion.ToString("N"), freshPayload.RootElement.GetProperty(MemberClient.SessionVersionClaim).GetString());
    }

    [Fact]
    [Trait("AC", "AC-3")]
    public async Task RotationCommittedAfterPasswordCheckRefusesSignInInsteadOfIssuingNewerVersion()
    {
        ApplicationUser ada = await CreateConfirmedMemberAsync(NewEmail("login-race"), "LoginRaceAda");
        var race = new RotateBeforeLookup(ada.Email!);
        using WebApplicationFactory<Program> racingApp = _app.WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services =>
            {
                services.AddSingleton(race);
                services.AddScoped<UserManager<ApplicationUser>, RotatingUserManager>();
            }));
        using HttpClient client = racingApp.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
            AllowAutoRedirect = false,
            HandleCookies = true
        });

        string? loginLocation = await FollowToLoginPageAsync(
            client, BuildAuthorizeUrl(CreatePkceChallenge(CreatePkceVerifier()), prompt: "login"));
        Assert.NotNull(loginLocation);
        IDocument loginDoc = await new HtmlParser().ParseDocumentAsync(await client.GetStringAsync(loginLocation));
        using var form = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = loginDoc.QuerySelector("input[name=__RequestVerificationToken]")!
                .GetAttribute("value")!,
            ["ReturnUrl"] = loginDoc.QuerySelector("input[name=ReturnUrl]")!.GetAttribute("value")!,
            ["Email"] = ada.Email!,
            ["Password"] = MemberPassword,
            ["RememberMe"] = "false"
        });
        using HttpResponseMessage loginPost = await client.PostAsync("/Account/MemberLogin", form);

        Assert.True(race.Rotated);
        Assert.Equal(HttpStatusCode.OK, loginPost.StatusCode);
        Assert.Contains("Invalid email or password.", await loginPost.Content.ReadAsStringAsync());
        (string? silentCode, string? error) = await TrySilentAuthorizeAsync(client);
        Assert.True(string.IsNullOrEmpty(silentCode));
        Assert.Equal("login_required", error);
    }

    [Fact]
    [Trait("AC", "AC-3")]
    public async Task SecurityStampRefreshKeepsMemberAndIdentityServerSessionClaims()
    {
        SecurityStampValidatorOptions options =
            _app.Services.GetRequiredService<IOptions<SecurityStampValidatorOptions>>().Value;
        Assert.NotNull(options.OnRefreshingPrincipal);

        string sessionVersion = Guid.NewGuid().ToString("N");
        var current = new ClaimsPrincipal(new ClaimsIdentity(
        [
            new Claim("sub", "member-subject"),
            new Claim("idp", "local"),
            new Claim("amr", "pwd"),
            new Claim("auth_time", "1765000000"),
            new Claim("member_remember", "yes"),
            new Claim(MemberClient.SessionVersionClaim, sessionVersion)
        ], "Identity.Application"));
        // What the Identity claims factory rebuilds from the user row: none of the session claims.
        var refreshed = new ClaimsPrincipal(new ClaimsIdentity([new Claim("sub", "member-subject")], "Identity.Application"));
        var context = new SecurityStampRefreshingPrincipalContext { CurrentPrincipal = current, NewPrincipal = refreshed };

        await options.OnRefreshingPrincipal(context);

        foreach (string type in new[] { "sub", "idp", "amr", "auth_time", "member_remember" })
            Assert.Single(context.NewPrincipal!.FindAll(type));
        Assert.Equal(sessionVersion, context.NewPrincipal!.FindFirst(MemberClient.SessionVersionClaim)?.Value);
        Assert.Single(context.NewPrincipal.FindAll(MemberClient.SessionVersionClaim));
    }

    [Fact]
    [Trait("AC", "AC-3")]
    public async Task PreRotationAuthorizationCodeCannotRedeemTokensAfterSessionRotation()
    {
        ApplicationUser ada = await CreateConfirmedMemberAsync(NewEmail("code-race"), "RaceAda");
        using HttpClient client = CreateCookieClient();
        (string code, string verifier) = await AuthorizeViaMemberLoginAsync(client, ada.Email!, MemberPassword, rememberMe: false);

        await using (AsyncServiceScope scope = _app.Services.CreateAsyncScope())
        {
            var access = scope.ServiceProvider.GetRequiredService<MemberAccess>();
            Guid? rotated = await access.RotateSessionAsync(ada.Id, CancellationToken.None);
            Assert.NotNull(rotated);
        }

        using HttpResponseMessage tokenResponse = await PostAuthorizationCodeAsync(client, code, verifier);
        Assert.Equal(HttpStatusCode.BadRequest, tokenResponse.StatusCode);
        using JsonDocument body = JsonDocument.Parse(await tokenResponse.Content.ReadAsStringAsync());
        Assert.Equal("invalid_grant", body.RootElement.GetProperty("error").GetString());
        Assert.False(body.RootElement.TryGetProperty("id_token", out _));
        Assert.False(body.RootElement.TryGetProperty("access_token", out _));
    }

    [Fact]
    [Trait("AC", "AC-3")]
    public async Task RotationSucceedsWhenGrantCleanupFailsAndLeftoverCodeStillCannotBeRedeemed()
    {
        ApplicationUser ada = await CreateConfirmedMemberAsync(NewEmail("cleanup"), "CleanupAda");
        var failingDelete = new FailMemberGrantDeleteOnce();
        using WebApplicationFactory<Program> failingApp = _app.WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services =>
                services.ConfigureDbContext<PersistedGrantDbContext>(options => options.AddInterceptors(failingDelete))));
        using HttpClient client = failingApp.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
            AllowAutoRedirect = false,
            HandleCookies = true
        });
        (string code, string verifier) = await AuthorizeViaMemberLoginAsync(client, ada.Email!, MemberPassword, rememberMe: false);

        await using (AsyncServiceScope scope = failingApp.Services.CreateAsyncScope())
        {
            Guid? rotated = await scope.ServiceProvider.GetRequiredService<MemberAccess>()
                .RotateSessionAsync(ada.Id, CancellationToken.None);
            Assert.True(failingDelete.Failed);
            Assert.NotNull(rotated);

            var identityDb = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            Assert.Equal(rotated, (await identityDb.Users.AsNoTracking().SingleAsync(u => u.Id == ada.Id)).SessionVersion);
            var operationalDb = scope.ServiceProvider.GetRequiredService<PersistedGrantDbContext>();
            Assert.NotEmpty(await operationalDb.PersistedGrants
                .Where(g => g.SubjectId == ada.Id && g.ClientId == MemberClient.Id)
                .ToListAsync());
        }

        // The grant survived the failed cleanup, but it is bound to the old version and cannot be redeemed.
        using HttpResponseMessage tokenResponse = await PostAuthorizationCodeAsync(client, code, verifier);
        Assert.Equal(HttpStatusCode.BadRequest, tokenResponse.StatusCode);
        using JsonDocument body = JsonDocument.Parse(await tokenResponse.Content.ReadAsStringAsync());
        Assert.Equal("invalid_grant", body.RootElement.GetProperty("error").GetString());
    }

    [Fact]
    [Trait("AC", "AC-3")]
    public async Task FreshnessEndpointAcceptsOnlyConfidentialMemberClientTokensWithoutUserSubject()
    {
        ApplicationUser ada = await CreateConfirmedMemberAsync(NewEmail("freshness"), "FreshAda");
        string issuer = await GetIssuerAsync();
        string currentVersion = ada.SessionVersion?.ToString("N") ?? Guid.NewGuid().ToString("N");
        var checkPayload = new { issuer, subject = ada.Id, sessionVersion = currentVersion };

        using HttpClient client = CreateCookieClient();

        using (HttpResponseMessage anon = await client.PostAsJsonAsync(MemberClient.SessionCheckPath, checkPayload))
            Assert.Equal(HttpStatusCode.Unauthorized, anon.StatusCode);

        using (HttpResponseMessage malformed = await PostWithBearerAsync(client, "not-a-jwt", checkPayload))
            Assert.Equal(HttpStatusCode.Unauthorized, malformed.StatusCode);

        string userDelegatedToken;
        string otherClientToken;
        string wrongAudienceToken;
        string staffId;
        await using (AsyncServiceScope scope = _app.Services.CreateAsyncScope())
        {
            var tools = ActivatorUtilities.CreateInstance<IdentityServerTools>(scope.ServiceProvider);
            userDelegatedToken = await tools.IssueJwtAsync(300, issuer, new Claim[]
            {
                new("client_id", MemberClient.Id),
                new("aud", MemberClient.InternalIdentityAudience),
                new("scope", MemberClient.SessionFreshnessScope),
                new(MemberClient.SessionVersionClaim, currentVersion),
                new("sub", ada.Id)
            }, CancellationToken.None);
            otherClientToken = await RequestClientCredentialsTokenAsync(client, "other-service", "other-secret");
            wrongAudienceToken = await tools.IssueJwtAsync(300, issuer, new Claim[]
            {
                new("client_id", MemberClient.Id),
                new("aud", Config.ApiScopeName),
                new("scope", MemberClient.SessionFreshnessScope)
            }, CancellationToken.None);

            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            staffId = (await db.Users.AsNoTracking().SingleAsync(u => u.Email == "admin@sales.local")).Id;
        }

        using (HttpResponseMessage userTokenResp = await PostWithBearerAsync(client, userDelegatedToken, checkPayload))
            Assert.Equal(HttpStatusCode.Forbidden, userTokenResp.StatusCode);

        using (HttpResponseMessage otherClientResp = await PostWithBearerAsync(client, otherClientToken, checkPayload))
            Assert.Equal(HttpStatusCode.Forbidden, otherClientResp.StatusCode);

        using (HttpResponseMessage wrongAudResp = await PostWithBearerAsync(client, wrongAudienceToken, checkPayload))
            Assert.Equal(HttpStatusCode.Forbidden, wrongAudResp.StatusCode);

        string clientToken = await RequestClientCredentialsTokenAsync(client);

        using (HttpResponseMessage activeResp = await PostWithBearerAsync(client, clientToken, checkPayload))
        {
            Assert.Equal(HttpStatusCode.OK, activeResp.StatusCode);
            Assert.Contains("no-store", activeResp.Headers.CacheControl?.ToString() ?? string.Empty);
            using JsonDocument body = JsonDocument.Parse(await activeResp.Content.ReadAsStringAsync());
            Assert.True(body.RootElement.GetProperty("active").GetBoolean());
        }

        using (HttpResponseMessage staleVersionResp = await PostWithBearerAsync(
            client, clientToken, new { issuer, subject = ada.Id, sessionVersion = Guid.NewGuid().ToString("N") }))
        {
            Assert.Equal(HttpStatusCode.OK, staleVersionResp.StatusCode);
            using JsonDocument body = JsonDocument.Parse(await staleVersionResp.Content.ReadAsStringAsync());
            Assert.False(body.RootElement.GetProperty("active").GetBoolean());
        }

        using (HttpResponseMessage wrongIssuerResp = await PostWithBearerAsync(
            client, clientToken, new { issuer = "https://other.test", subject = ada.Id, sessionVersion = currentVersion }))
        {
            Assert.Equal(HttpStatusCode.OK, wrongIssuerResp.StatusCode);
            using JsonDocument body = JsonDocument.Parse(await wrongIssuerResp.Content.ReadAsStringAsync());
            Assert.False(body.RootElement.GetProperty("active").GetBoolean());
        }

        using (HttpResponseMessage staffResp = await PostWithBearerAsync(
            client, clientToken, new { issuer, subject = staffId, sessionVersion = currentVersion }))
        {
            Assert.Equal(HttpStatusCode.OK, staffResp.StatusCode);
            using JsonDocument body = JsonDocument.Parse(await staffResp.Content.ReadAsStringAsync());
            Assert.False(body.RootElement.GetProperty("active").GetBoolean());
        }
    }

    [Fact]
    public async Task AdminRevocationPasswordResetAndSuspensionImmediatelyInvalidateMemberSessions()
    {
        ApplicationUser revokedMember = await CreateConfirmedMemberAsync(NewEmail("admin-revoke"), "RevokeAda");
        ApplicationUser resetMember = await CreateConfirmedMemberAsync(NewEmail("admin-reset"), "ResetAda");
        ApplicationUser suspendedMember = await CreateConfirmedMemberAsync(NewEmail("admin-suspend"), "SuspendAda");

        using HttpClient client = CreateCookieClient();
        string issuer = await GetIssuerAsync();
        string clientToken = await RequestClientCredentialsTokenAsync(client);

        // Capture a pre-suspension authorization code to verify MemberProfileService rejects suspended users too.
        using HttpClient suspendedBrowser = CreateCookieClient();
        (string suspendedCode, string suspendedVerifier) = await AuthorizeViaMemberLoginAsync(
            suspendedBrowser, suspendedMember.Email!, MemberPassword, rememberMe: false);

        string revokedVersion = revokedMember.SessionVersion!.Value.ToString("N");
        string resetVersion = resetMember.SessionVersion!.Value.ToString("N");
        string suspendedVersion = suspendedMember.SessionVersion!.Value.ToString("N");

        await using (AsyncServiceScope scope = _app.Services.CreateAsyncScope())
        {
            var service = scope.ServiceProvider.GetRequiredService<IUserDetailsService>();

            UserAccessRevokeResult revokeResult = await service.RevokeUserAccessAsync(
                new UserActionContext(UserId.Create(revokedMember.Id), UserId.Create("other-admin")));
            Assert.True(revokeResult.Success, revokeResult.ErrorMessage);

            PasswordResetResult resetResult = await service.ResetPasswordAsync(
                UserId.Create(resetMember.Id), "RotatedPass9!");
            Assert.True(resetResult.Success, resetResult.ErrorMessage);

            UserSuspendResult suspendResult = await service.SuspendUserAsync(
                new UserActionContext(UserId.Create(suspendedMember.Id), UserId.Create("other-admin")));
            Assert.True(suspendResult.Success, suspendResult.ErrorMessage);
        }

        foreach ((string subject, string version) in new[]
        {
            (revokedMember.Id, revokedVersion),
            (resetMember.Id, resetVersion),
            (suspendedMember.Id, suspendedVersion)
        })
        {
            using HttpResponseMessage resp = await PostWithBearerAsync(
                client, clientToken, new { issuer, subject, sessionVersion = version });
            Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
            using JsonDocument body = JsonDocument.Parse(await resp.Content.ReadAsStringAsync());
            Assert.False(body.RootElement.GetProperty("active").GetBoolean());
        }

        using HttpResponseMessage suspendedTokenResp = await PostAuthorizationCodeAsync(
            suspendedBrowser, suspendedCode, suspendedVerifier);
        Assert.Equal(HttpStatusCode.BadRequest, suspendedTokenResp.StatusCode);
        using JsonDocument tokenError = JsonDocument.Parse(await suspendedTokenResp.Content.ReadAsStringAsync());
        Assert.Equal("invalid_grant", tokenError.RootElement.GetProperty("error").GetString());
    }

    private HttpClient CreateCookieClient() => _app.CreateClient(new WebApplicationFactoryClientOptions
    {
        BaseAddress = new Uri("https://localhost"),
        AllowAutoRedirect = false,
        HandleCookies = true
    });

    private async Task<ApplicationUser> CreateConfirmedMemberAsync(string email, string profileName)
    {
        using HttpClient client = CreateCookieClient();
        string html = await client.GetStringAsync("/Account/Register");
        IDocument doc = await new HtmlParser().ParseDocumentAsync(html);
        string token = doc.QuerySelector("input[name=__RequestVerificationToken]")!.GetAttribute("value")!;
        using var form = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = token,
            ["Input.FullName"] = "Member User",
            ["Input.ProfileName"] = profileName,
            ["Input.Email"] = email,
            ["Input.Password"] = MemberPassword,
            ["Input.ConfirmPassword"] = MemberPassword,
            ["Input.PrivacyConsent"] = "true",
            ["Input.IsAdult"] = "true"
        });
        using HttpResponseMessage regResponse = await client.PostAsync("/Account/Register", form);
        Assert.Equal(HttpStatusCode.OK, regResponse.StatusCode);

        await using AsyncServiceScope scope = _app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        RegistrationMail mail = await db.RegistrationMail.AsNoTracking()
            .SingleAsync(m => m.Recipient == email && m.Kind == RegistrationMailKind.Confirmation);
        var access = scope.ServiceProvider.GetRequiredService<MemberAccess>();
        ConfirmationResult confirmed = await access.ConfirmAsync(mail.ConfirmationToken, CancellationToken.None);
        Assert.Equal(ConfirmationResult.Confirmed, confirmed);

        return await db.Users.AsNoTracking().SingleAsync(u => u.Email == email);
    }

    private async Task<string> GetIssuerAsync()
    {
        using HttpClient client = CreateCookieClient();
        string json = await client.GetStringAsync("/.well-known/openid-configuration");
        using JsonDocument doc = JsonDocument.Parse(json);
        return doc.RootElement.GetProperty("issuer").GetString()!;
    }

    private static async Task<(string Code, string Verifier)> AuthorizeViaMemberLoginAsync(
        HttpClient client, string email, string password, bool rememberMe)
    {
        string verifier = CreatePkceVerifier();
        string challenge = CreatePkceChallenge(verifier);
        string authorizeUrl = BuildAuthorizeUrl(challenge, prompt: "login");

        string? loginLocation = await FollowToLoginPageAsync(client, authorizeUrl);
        Assert.NotNull(loginLocation);

        string loginHtml = await client.GetStringAsync(loginLocation);
        IDocument loginDoc = await new HtmlParser().ParseDocumentAsync(loginHtml);
        string token = loginDoc.QuerySelector("input[name=__RequestVerificationToken]")!.GetAttribute("value")!;
        string returnUrl = loginDoc.QuerySelector("input[name=ReturnUrl]")!.GetAttribute("value")!;

        using var form = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = token,
            ["ReturnUrl"] = returnUrl,
            ["Email"] = email,
            ["Password"] = password,
            ["RememberMe"] = rememberMe ? "true" : "false"
        });
        using HttpResponseMessage loginPost = await client.PostAsync("/Account/MemberLogin", form);
        Assert.Equal(HttpStatusCode.Redirect, loginPost.StatusCode);

        using HttpResponseMessage callback = await client.GetAsync(loginPost.Headers.Location!);
        Assert.True(callback.StatusCode is HttpStatusCode.Redirect or HttpStatusCode.SeeOther);
        Uri redirect = callback.Headers.Location!;
        Assert.StartsWith(RedirectUri, redirect.OriginalString, StringComparison.Ordinal);
        string code = QueryHelpers.ParseQuery(redirect.Query)["code"].ToString();
        Assert.False(string.IsNullOrEmpty(code));
        return (code, verifier);
    }

    private static async Task<(string? Code, string? Error)> TrySilentAuthorizeAsync(HttpClient client)
    {
        string challenge = CreatePkceChallenge(CreatePkceVerifier());
        string authorizeUrl = BuildAuthorizeUrl(challenge, prompt: "none");
        using HttpResponseMessage response = await client.GetAsync(authorizeUrl);
        Assert.True(response.StatusCode is HttpStatusCode.Redirect or HttpStatusCode.SeeOther);
        Uri location = response.Headers.Location!;
        if (!location.IsAbsoluteUri)
            return (null, "redirected_to_login");
        var query = QueryHelpers.ParseQuery(location.Query);
        string? code = query.TryGetValue("code", out var c) ? c.ToString() : null;
        string? error = query.TryGetValue("error", out var e) ? e.ToString() : null;
        return (code, error);
    }

    private static async Task<string?> FollowToLoginPageAsync(HttpClient client, string startUrl)
    {
        string current = startUrl;
        for (int i = 0; i < 4; i++)
        {
            using HttpResponseMessage response = await client.GetAsync(current);
            if (response.StatusCode == HttpStatusCode.OK)
                return current;
            Assert.True(response.StatusCode is HttpStatusCode.Redirect or HttpStatusCode.SeeOther);
            current = response.Headers.Location!.OriginalString;
        }
        return null;
    }

    private static async Task SignInStaffAsync(HttpClient client, string username, string password)
    {
        string html = await client.GetStringAsync("/Account/Login");
        IDocument doc = await new HtmlParser().ParseDocumentAsync(html);
        string token = doc.QuerySelector("input[name=__RequestVerificationToken]")!.GetAttribute("value")!;
        using var form = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = token,
            ["Input.Username"] = username,
            ["Input.Password"] = password
        });
        using HttpResponseMessage post = await client.PostAsync("/Account/Login", form);
        Assert.Equal(HttpStatusCode.Redirect, post.StatusCode);
    }

    private static Task<HttpResponseMessage> PostAuthorizationCodeAsync(HttpClient client, string code, string verifier)
    {
        var form = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["grant_type"] = "authorization_code",
            ["code"] = code,
            ["redirect_uri"] = RedirectUri,
            ["client_id"] = MemberClient.Id,
            ["client_secret"] = MemberClientSecret,
            ["code_verifier"] = verifier
        });
        return client.PostAsync("/connect/token", form);
    }

    private static async Task<JsonDocument> ExchangeCodeAsync(HttpClient client, string code, string verifier)
    {
        using HttpResponseMessage response = await PostAuthorizationCodeAsync(client, code, verifier);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return JsonDocument.Parse(await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Should_MatchTheFreshnessScopeOrdinallyWithinASpacedList_When_AuthorizingTheCaller()
    {
        ApplicationUser ada = await CreateConfirmedMemberAsync(NewEmail("freshness-scope"), "ScopeAda");
        string issuer = await GetIssuerAsync();
        string version = ada.SessionVersion?.ToString("N") ?? Guid.NewGuid().ToString("N");
        var checkPayload = new { issuer, subject = ada.Id, sessionVersion = version };
        const string scope = MemberClient.SessionFreshnessScope;
        string?[] scopeClaims = [$"  openid {scope}  other ", scope.ToUpperInvariant(), $"{scope}x", null];
        using HttpClient client = CreateCookieClient();

        var statuses = new List<HttpStatusCode>();
        foreach (string? scopeClaim in scopeClaims)
        {
            string token;
            await using (AsyncServiceScope serviceScope = _app.Services.CreateAsyncScope())
            {
                var tools = ActivatorUtilities.CreateInstance<IdentityServerTools>(serviceScope.ServiceProvider);
                var claims = new List<Claim>
                {
                    new("client_id", MemberClient.Id),
                    new("aud", MemberClient.InternalIdentityAudience)
                };
                if (scopeClaim is not null)
                    claims.Add(new Claim("scope", scopeClaim));
                token = await tools.IssueJwtAsync(300, issuer, claims, CancellationToken.None);
            }

            using HttpResponseMessage response = await PostWithBearerAsync(client, token, checkPayload);
            statuses.Add(response.StatusCode);
        }

        Assert.Equal(
            new[] { HttpStatusCode.OK, HttpStatusCode.Forbidden, HttpStatusCode.Forbidden, HttpStatusCode.Forbidden },
            statuses);
    }

    private static Task<string> RequestClientCredentialsTokenAsync(HttpClient client) =>
        RequestClientCredentialsTokenAsync(client, MemberClient.Id, MemberClientSecret);

    private static async Task<string> RequestClientCredentialsTokenAsync(
        HttpClient client, string clientId, string clientSecret)
    {
        using var form = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["grant_type"] = "client_credentials",
            ["client_id"] = clientId,
            ["client_secret"] = clientSecret,
            ["scope"] = MemberClient.SessionFreshnessScope
        });
        using HttpResponseMessage response = await client.PostAsync("/connect/token", form);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using JsonDocument body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return body.RootElement.GetProperty("access_token").GetString()!;
    }

    private static async Task<HttpResponseMessage> PostWithBearerAsync(HttpClient client, string token, object payload)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, MemberClient.SessionCheckPath)
        {
            Content = JsonContent.Create(payload)
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return await client.SendAsync(request);
    }

    private static string BuildAuthorizeUrl(string challenge, string prompt) =>
        QueryHelpers.AddQueryString("/connect/authorize", new Dictionary<string, string?>
        {
            ["client_id"] = MemberClient.Id,
            ["redirect_uri"] = RedirectUri,
            ["response_type"] = "code",
            ["scope"] = $"openid {MemberClient.Scope}",
            ["code_challenge"] = challenge,
            ["code_challenge_method"] = "S256",
            ["state"] = Guid.NewGuid().ToString("N"),
            ["nonce"] = Guid.NewGuid().ToString("N"),
            ["prompt"] = prompt
        });

    private static string CreatePkceVerifier() =>
        WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(32));

    private static string CreatePkceChallenge(string verifier) =>
        WebEncoders.Base64UrlEncode(SHA256.HashData(Encoding.ASCII.GetBytes(verifier)));

    private static JsonDocument DecodeJwtPayload(string jwt)
    {
        string[] parts = jwt.Split('.');
        Assert.Equal(3, parts.Length);
        return JsonDocument.Parse(WebEncoders.Base64UrlDecode(parts[1]));
    }

    private sealed class RotateBeforeLookup(string email)
    {
        private string? pending = email;
        public bool Rotated { get; private set; }

        public async Task RunOnceAsync(string lookupEmail, IServiceScopeFactory scopes, ApplicationDbContext requestDb)
        {
            if (!string.Equals(lookupEmail, pending, StringComparison.OrdinalIgnoreCase)
                || Interlocked.Exchange(ref pending, null) is null)
                return;

            await using (AsyncServiceScope other = scopes.CreateAsyncScope())
            {
                var db = other.ServiceProvider.GetRequiredService<ApplicationDbContext>();
                string subject = (await db.Users.AsNoTracking().SingleAsync(u => u.Email == lookupEmail)).Id;
                Assert.NotNull(await other.ServiceProvider.GetRequiredService<MemberAccess>()
                    .RotateSessionAsync(subject, CancellationToken.None));
            }

            // Read the committed row, as a lookup that does not share the password check's tracked entity would.
            requestDb.ChangeTracker.Clear();
            Rotated = true;
        }
    }

    // Commits a session rotation between the locked password check and the sign-in's user lookup.
    private sealed class RotatingUserManager(
        IUserStore<ApplicationUser> store,
        IOptions<IdentityOptions> options,
        IPasswordHasher<ApplicationUser> passwordHasher,
        IEnumerable<IUserValidator<ApplicationUser>> userValidators,
        IEnumerable<IPasswordValidator<ApplicationUser>> passwordValidators,
        ILookupNormalizer keyNormalizer,
        IdentityErrorDescriber errors,
        IServiceProvider services,
        ILogger<UserManager<ApplicationUser>> logger,
        IServiceScopeFactory scopes,
        ApplicationDbContext requestDb,
        RotateBeforeLookup race)
        : UserManager<ApplicationUser>(store, options, passwordHasher, userValidators, passwordValidators,
            keyNormalizer, errors, services, logger)
    {
        public override async Task<ApplicationUser?> FindByEmailAsync(string email)
        {
            await race.RunOnceAsync(email, scopes, requestDb);
            return await base.FindByEmailAsync(email);
        }
    }

    // Fails the first member-grant cleanup DELETE, as a timed-out or unreachable operational store would.
    private sealed class FailMemberGrantDeleteOnce : DbCommandInterceptor
    {
        private int pending = 1;
        public bool Failed => Volatile.Read(ref pending) == 0;

        public override ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(DbCommand command,
            CommandEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            if (command.CommandText.Contains("DELETE", StringComparison.OrdinalIgnoreCase)
                && command.CommandText.Contains("[SubjectId]", StringComparison.Ordinal)
                && Interlocked.Exchange(ref pending, 0) == 1)
                throw new SimulatedDbException();
            return base.NonQueryExecutingAsync(command, eventData, result, cancellationToken);
        }
    }

    private sealed class SimulatedDbException() : DbException("Simulated operational store failure.");

    private static string NewEmail(string prefix) => $"{prefix}-{Guid.NewGuid():N}@example.test";

    public async Task InitializeAsync()
    {
        await using AsyncServiceScope scope = _app.Services.CreateAsyncScope();
        var configDb = scope.ServiceProvider.GetRequiredService<ConfigurationDbContext>();
        if (!await configDb.IdentityResources.AnyAsync(r => r.Name == "openid"))
        {
            configDb.IdentityResources.Add(new Duende.IdentityServer.Models.IdentityResources.OpenId().ToEntity());
            await configDb.SaveChangesAsync();
        }

        await MemberClient.SeedAsync(configDb, "https://localhost:5010", MemberClientSecret);

        if (!await configDb.Clients.AnyAsync(c => c.ClientId == "other-service"))
        {
            configDb.Clients.Add(new Duende.IdentityServer.Models.Client
            {
                ClientId = "other-service",
                AllowedGrantTypes = Duende.IdentityServer.Models.GrantTypes.ClientCredentials,
                ClientSecrets = { new Duende.IdentityServer.Models.Secret("other-secret".Sha256()) },
                AllowedScopes = { MemberClient.SessionFreshnessScope }
            }.ToEntity());
            await configDb.SaveChangesAsync();
        }
    }

    public Task DisposeAsync()
    {
        _app.Dispose();
        return Task.CompletedTask;
    }
}
