using System.Collections.Concurrent;
using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using AngleSharp.Html.Parser;
using MarketConnect.Data;
using MarketConnect.Domain;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Microsoft.IdentityModel.Tokens;

namespace MarketConnect.App.Tests;

[Trait("Story", "US-0057")]
public sealed class SessionFreshnessTests(ProfileDatabase database) : IClassFixture<ProfileDatabase>
{
    private const string Authority = "https://identity.test";
    private const string ClientSecret = "app-session-test-secret";

    [Theory]
    [Trait("AC", "AC-3")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task OrdinaryAndRememberedTicketsPreservePersistenceFixedExpiryAndRequireSessionVersion(bool remembered)
    {
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var clock = new FakeTimeProvider(new DateTimeOffset(2026, 12, 15, 11, 0, 0, TimeSpan.Zero));
        var store = new MemberTickets(cache, clock);

        string version = Guid.NewGuid().ToString("N");
        var principal = CreateMemberPrincipal("https://issuer.test", "ada-1", version, remembered ? "yes" : "no");
        var properties = new AuthenticationProperties
        {
            IsPersistent = remembered,
            AllowRefresh = false,
            ExpiresUtc = clock.GetUtcNow().AddDays(30)
        };
        var ticket = new AuthenticationTicket(principal, properties, "Cookies");

        string key = await store.StoreAsync(ticket);
        AuthenticationTicket? stored = await store.RetrieveAsync(key);
        Assert.NotNull(stored);
        Assert.Equal(remembered, stored.Properties.IsPersistent);

        clock.Advance(TimeSpan.FromDays(15));
        await store.RenewAsync(key, new AuthenticationTicket(
            principal,
            new AuthenticationProperties { IsPersistent = remembered, ExpiresUtc = clock.GetUtcNow().AddDays(30) },
            "Cookies"));
        clock.Advance(TimeSpan.FromDays(15));
        Assert.Null(await store.RetrieveAsync(key));

        Assert.True(MemberAuthentication.TryGetSession(principal, out MemberSession parsed));
        Assert.Equal("https://issuer.test", parsed.Issuer);
        Assert.Equal("ada-1", parsed.Subject);
        Assert.Equal(version, parsed.SessionVersion);

        Assert.False(MemberAuthentication.TryGetSession(
            CreateMemberPrincipal("https://issuer.test", "ada-1", null, "no"), out _));
        Assert.False(MemberAuthentication.TryGetSession(
            CreateMemberPrincipal("https://issuer.test", "ada-1", "not-a-guid", "no"), out _));
        Assert.False(MemberAuthentication.TryGetSession(
            CreateMemberPrincipal("https://issuer.test", "ada-1", Guid.Empty.ToString("N"), "no"), out _));
        Assert.False(MemberAuthentication.TryGetSession(
            CreateMemberPrincipal(null, "ada-1", version, "no"), out _));
    }

    [Fact]
    [Trait("AC", "AC-3")]
    public async Task RotationRejectsProtectedReadsAndWritesAcrossTwoAppInstancesWhileOtherMemberAndFreshLoginSucceed()
    {
        using var authority = new TestAuthorityHandler();
        string adaSub = $"ada-{Guid.NewGuid():N}";
        string beaSub = $"bea-{Guid.NewGuid():N}";
        string adaV1 = authority.RegisterMember(adaSub);
        authority.RegisterMember(beaSub);

        using WebApplicationFactory<Program> instance1 = CreateAppFactory(authority);
        using WebApplicationFactory<Program> instance2 = CreateAppFactory(authority);

        using HttpClient adaOrdinaryClient = CreateBrowserClient(instance1);
        using HttpClient adaRememberedClient = CreateBrowserClient(instance2);
        using HttpClient beaClient = CreateBrowserClient(instance1);

        Guid adaProfileId = await SignInAndGetProfileIdAsync(adaOrdinaryClient, authority, adaSub, "Ada", rememberMe: false);
        Guid adaProfileId2 = await SignInAndGetProfileIdAsync(adaRememberedClient, authority, adaSub, "Ada", rememberMe: true);
        Assert.Equal(adaProfileId, adaProfileId2);
        Guid beaProfileId = await SignInAndGetProfileIdAsync(beaClient, authority, beaSub, "Bea", rememberMe: false);

        string adaToken1 = await GetPrivacyTokenAsync(adaOrdinaryClient, adaProfileId);
        string adaToken2 = await GetPrivacyTokenAsync(adaRememberedClient, adaProfileId);
        string beaToken = await GetPrivacyTokenAsync(beaClient, beaProfileId);

        string adaV2 = authority.RotateMember(adaSub);
        Assert.NotEqual(adaV1, adaV2);

        // Both Ada sessions fail immediately on protected GET and POST without modifying SQL.
        using (HttpResponseMessage get1 = await adaOrdinaryClient.GetAsync($"/profiles/{adaProfileId}"))
            AssertOidcChallenge(get1);
        using (HttpResponseMessage post1 = await PostPrivacyAsync(adaOrdinaryClient, adaProfileId, adaToken1, isPrivate: false))
            AssertOidcChallenge(post1);

        using (HttpResponseMessage get2 = await adaRememberedClient.GetAsync($"/profiles/{adaProfileId}"))
            AssertOidcChallenge(get2);
        using (HttpResponseMessage post2 = await PostPrivacyAsync(adaRememberedClient, adaProfileId, adaToken2, isPrivate: false))
            AssertOidcChallenge(post2);

        // Local tickets were evicted from both instances for Ada.
        Assert.Equal(1, TicketCount(instance1)); // Only Bea remains in instance1.
        Assert.Equal(0, TicketCount(instance2)); // Ada evicted in instance2.

        await using (MarketConnectDbContext verifyDb = database.Open())
        {
            var adaSaved = await verifyDb.Profiles.AsNoTracking().SingleAsync(p => p.Id == adaProfileId);
            Assert.True(adaSaved.IsPrivate);
        }

        // Bea continues working uninterrupted on both read and write.
        using (HttpResponseMessage beaGet = await beaClient.GetAsync($"/profiles/{beaProfileId}"))
            Assert.Equal(HttpStatusCode.OK, beaGet.StatusCode);
        using (HttpResponseMessage beaPost = await PostPrivacyAsync(beaClient, beaProfileId, beaToken, isPrivate: false))
            Assert.Equal(HttpStatusCode.Redirect, beaPost.StatusCode);

        await using (MarketConnectDbContext verifyDb = database.Open())
        {
            var beaSaved = await verifyDb.Profiles.AsNoTracking().SingleAsync(p => p.Id == beaProfileId);
            Assert.False(beaSaved.IsPrivate);
        }

        // Ada's fresh sign-in with V2 succeeds.
        using HttpClient adaFreshClient = CreateBrowserClient(instance1);
        Guid freshProfileId = await SignInAndGetProfileIdAsync(adaFreshClient, authority, adaSub, "Ada", rememberMe: false);
        Assert.Equal(adaProfileId, freshProfileId);
        using HttpResponseMessage adaFreshGet = await adaFreshClient.GetAsync($"/profiles/{adaProfileId}");
        Assert.Equal(HttpStatusCode.OK, adaFreshGet.StatusCode);
    }

    [Fact]
    [Trait("AC", "AC-3")]
    public async Task DelayedOidcCallbackWithStaleVersionFailsWithoutStoringMemberTicket()
    {
        using var authority = new TestAuthorityHandler();
        string adaSub = $"delay-{Guid.NewGuid():N}";
        authority.RegisterMember(adaSub);

        using WebApplicationFactory<Program> app = CreateAppFactory(authority);
        using HttpClient client = CreateBrowserClient(app);

        using HttpResponseMessage challenge = await client.GetAsync("/");
        AssertOidcChallenge(challenge);
        var query = QueryHelpers.ParseQuery(challenge.Headers.Location!.Query);
        string state = query["state"].ToString();
        string nonce = query["nonce"].ToString();

        string staleCode = authority.IssueAuthorizationCode(adaSub, "DelayedAda", "no", nonce);
        authority.RotateMember(adaSub);

        string callbackUrl = QueryHelpers.AddQueryString("/signin-oidc", new Dictionary<string, string?>
        {
            ["code"] = staleCode,
            ["state"] = state
        });
        using HttpResponseMessage callbackResponse = await client.GetAsync(callbackUrl);

        Assert.Equal(HttpStatusCode.Redirect, callbackResponse.StatusCode);
        Assert.Equal("/", callbackResponse.Headers.Location?.OriginalString);
        Assert.Equal(1, authority.SessionCheckCalls);
        bool setsMemberCookie = callbackResponse.Headers.TryGetValues("Set-Cookie", out IEnumerable<string>? cookies)
            && cookies.Any(c => c.Contains("__Host-MarketConnect.Member=", StringComparison.Ordinal)
                && !c.Contains("__Host-MarketConnect.Member=;", StringComparison.Ordinal));
        Assert.False(setsMemberCookie);
        Assert.Equal(0, TicketCount(app));

        using HttpResponseMessage after = await client.GetAsync("/");
        AssertOidcChallenge(after);
    }

    [Fact]
    [Trait("AC", "AC-3")]
    public async Task FreshnessOutageDeniesProtectedReadAndWriteWith503RetryAndRecoversWithoutReLogin()
    {
        using var authority = new TestAuthorityHandler();
        string adaSub = $"outage-{Guid.NewGuid():N}";
        authority.RegisterMember(adaSub);

        using WebApplicationFactory<Program> app = CreateAppFactory(authority);
        using HttpClient client = CreateBrowserClient(app);

        Guid profileId = await SignInAndGetProfileIdAsync(client, authority, adaSub, "OutageAda", rememberMe: true);
        string token = await GetPrivacyTokenAsync(client, profileId);

        authority.OutageMode = AuthorityOutageMode.Http503;
        using (HttpResponseMessage outageGet = await client.GetAsync($"/profiles/{profileId}"))
        {
            Assert.Equal(HttpStatusCode.ServiceUnavailable, outageGet.StatusCode);
            Assert.Contains("no-store", outageGet.Headers.CacheControl?.ToString() ?? string.Empty);
            string html = await outageGet.Content.ReadAsStringAsync();
            Assert.Contains("Try again", html);
        }

        using (HttpResponseMessage outagePost = await PostPrivacyAsync(client, profileId, token, isPrivate: false))
        {
            Assert.Equal(HttpStatusCode.ServiceUnavailable, outagePost.StatusCode);
            Assert.Contains("no-store", outagePost.Headers.CacheControl?.ToString() ?? string.Empty);
        }

        authority.OutageMode = AuthorityOutageMode.Timeout;
        using (HttpResponseMessage timeoutGet = await client.GetAsync($"/profiles/{profileId}"))
        {
            Assert.Equal(HttpStatusCode.ServiceUnavailable, timeoutGet.StatusCode);
            Assert.Contains("no-store", timeoutGet.Headers.CacheControl?.ToString() ?? string.Empty);
        }

        await using (MarketConnectDbContext verifyDb = database.Open())
        {
            var saved = await verifyDb.Profiles.AsNoTracking().SingleAsync(p => p.Id == profileId);
            Assert.True(saved.IsPrivate);
        }

        authority.OutageMode = AuthorityOutageMode.None;
        using HttpResponseMessage recoveredGet = await client.GetAsync($"/profiles/{profileId}");
        Assert.Equal(HttpStatusCode.OK, recoveredGet.StatusCode);
        Assert.Equal(1, TicketCount(app));
    }

    [Fact]
    [Trait("AC", "AC-3")]
    public async Task SignOutDuringFreshnessOutageClearsCookieAndTicketWithoutSessionCheck()
    {
        using var authority = new TestAuthorityHandler();
        string adaSub = $"logout-outage-{Guid.NewGuid():N}";
        authority.RegisterMember(adaSub);

        using WebApplicationFactory<Program> app = CreateAppFactory(authority);
        using HttpClient client = CreateBrowserClient(app);

        await SignInAndGetProfileIdAsync(client, authority, adaSub, "LogoutAda", rememberMe: true);
        var home = await new HtmlParser().ParseDocumentAsync(await client.GetStringAsync("/"));
        string token = home.QuerySelector("form[action='/Logout'] input[name=__RequestVerificationToken]")!
            .GetAttribute("value")!;
        Assert.Equal(1, TicketCount(app));

        authority.OutageMode = AuthorityOutageMode.Http503;
        int checksBefore = authority.SessionCheckCalls;
        using (HttpResponseMessage logout = await client.PostAsync("/Logout", new FormUrlEncodedContent(
                   new Dictionary<string, string> { ["__RequestVerificationToken"] = token })))
        {
            Assert.Equal(HttpStatusCode.Redirect, logout.StatusCode);
            Assert.Contains(logout.Headers.GetValues("Set-Cookie"),
                cookie => cookie.StartsWith("__Host-MarketConnect.Member=;", StringComparison.Ordinal));
        }

        Assert.Equal(checksBefore, authority.SessionCheckCalls);
        Assert.Equal(0, TicketCount(app));

        authority.OutageMode = AuthorityOutageMode.None;
        using HttpResponseMessage after = await client.GetAsync("/");
        AssertOidcChallenge(after);
    }

    [Theory]
    [Trait("AC", "AC-3")]
    [InlineData("")]
    [InlineData("null")]
    [InlineData("{}")]
    [InlineData("{\"active\":null}")]
    [InlineData("{\"active\":\"false\"}")]
    public async Task SessionCheckSuccessWithoutActiveVerdictIsTreatedAsOutageNotRevocation(string body)
    {
        using var authority = new TestAuthorityHandler();
        string adaSub = $"malformed-{Guid.NewGuid():N}";
        authority.RegisterMember(adaSub);

        using WebApplicationFactory<Program> app = CreateAppFactory(authority);
        using HttpClient client = CreateBrowserClient(app);

        Guid profileId = await SignInAndGetProfileIdAsync(client, authority, adaSub, "MalformedAda", rememberMe: false);

        authority.SessionCheckBodyOverride = body;
        using (HttpResponseMessage malformed = await client.GetAsync($"/profiles/{profileId}"))
        {
            Assert.Equal(HttpStatusCode.ServiceUnavailable, malformed.StatusCode);
            Assert.False(malformed.Headers.TryGetValues("Set-Cookie", out IEnumerable<string>? cookies)
                && cookies.Any(c => c.StartsWith("__Host-MarketConnect.Member=;", StringComparison.Ordinal)));
        }

        Assert.Equal(1, TicketCount(app));

        authority.SessionCheckBodyOverride = null;
        using HttpResponseMessage recovered = await client.GetAsync($"/profiles/{profileId}");
        Assert.Equal(HttpStatusCode.OK, recovered.StatusCode);
    }

    [Fact, Trait("Story", "US-0060"), Trait("AC", "AC-9"), Trait("AC", "AC-10")]
    public async Task ExistingSessionIsRestrictedImmediatelyUntilReinstatedAndCanStillSignOut()
    {
        using var authority = new TestAuthorityHandler();
        using var app = CreateAppFactory(authority).WithWebHostBuilder(builder =>
            builder.UseSetting("Moderation:SupportContactUrl", "https://help.example.test/contact"));
        using var client = CreateBrowserClient(app);
        string subject = $"restricted-{Guid.NewGuid():N}";
        authority.RegisterMember(subject);
        Guid id = await SignInAndGetProfileIdAsync(client, authority, subject, "Dara", true);
        string token = await GetPrivacyTokenAsync(client, id);
        await using var db = database.Open();
        var listing = new Listing { OwnerId = id, Title = "Cordless drill", PickupId = Localities.Find("Maynooth")!.Id };
        var photo = new ListingPhoto { OwnerId = id, Listing = listing, Jpeg = [1, 2, 3] };
        db.Add(photo);
        await db.SaveChangesAsync();
        using var visitor = CreateBrowserClient(app);
        string photoPath = $"/Listings/Photo/{photo.Id}";
        Assert.Equal(photo.Jpeg, await visitor.GetByteArrayAsync(photoPath));
        var workflow = new ModerationWorkflow(db, TimeProvider.System);
        Assert.True(await workflow.SuspendMemberAsync("sys", Authority, id, null, "Repeated harassment", new NoCounterparties()));
        Assert.Equal(HttpStatusCode.NotFound, (await visitor.GetAsync(photoPath)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await visitor.GetAsync($"/Listings/Details/{listing.Id}")).StatusCode);
        foreach (string path in new[] { "/", "/Discover", "/Activity", "/Listings/Mine", "/Suggestions", $"/profiles/{id}", photoPath })
        {
            using var response = await client.GetAsync(path);
            Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
            Assert.Equal("/Suspended", response.Headers.Location?.OriginalString);
        }
        foreach (string path in new[] { "/Listings/Edit", $"/Listings/Edit/{listing.Id}", "/Listings/Mine",
                     $"/report/profile/{Guid.NewGuid()}", $"/profiles/{id}", "/Activity" })
        {
            using var form = new FormUrlEncodedContent(new Dictionary<string, string> { ["__RequestVerificationToken"] = token });
            using var response = await client.PostAsync(path, form);
            Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
            Assert.Equal("/Suspended", response.Headers.Location?.OriginalString);
        }
        var page = await new HtmlParser().ParseDocumentAsync(await client.GetStringAsync("/Suspended"));
        Assert.Contains("Dara", page.Body!.TextContent);
        Assert.Contains("Repeated harassment", page.Body.TextContent);
        Assert.Equal("https://help.example.test/contact", page.QuerySelector("main a")!.GetAttribute("href"));
        Assert.Null(page.QuerySelector("header a"));
        var entry = await db.MemberSuspensions.SingleAsync(s => s.MemberProfileId == id);
        Assert.True(await workflow.ReinstateMemberAsync("sys", Authority, id, entry.Id, null));
        Assert.Equal(photo.Jpeg, await visitor.GetByteArrayAsync(photoPath));
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/")).StatusCode);
        Assert.Equal("/", (await client.GetAsync("/Suspended")).Headers.Location?.OriginalString);
        Assert.True(await workflow.SuspendMemberAsync("sys", Authority, id, null, "Second incident", new NoCounterparties()));
        string signOut = page.QuerySelector("form[action='/Logout'] input[name=__RequestVerificationToken]")!.GetAttribute("value")!;
        using var logout = await client.PostAsync("/Logout", new FormUrlEncodedContent(
            new Dictionary<string, string> { ["__RequestVerificationToken"] = signOut }));
        Assert.Equal(HttpStatusCode.Redirect, logout.StatusCode);
        Assert.Equal(0, TicketCount(app));
    }

    private WebApplicationFactory<Program> CreateAppFactory(TestAuthorityHandler authority) =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Development");
            builder.UseSetting("ConnectionStrings:MarketConnectDb", database.Options().Extensions
                .OfType<Microsoft.EntityFrameworkCore.Infrastructure.RelationalOptionsExtension>()
                .First().ConnectionString);
            builder.UseSetting("Identity:Authority", Authority);
            builder.UseSetting("Identity:ClientSecret", ClientSecret);
            builder.ConfigureTestServices(services =>
            {
                services.Configure<OpenIdConnectOptions>(OpenIdConnectDefaults.AuthenticationScheme, options =>
                {
                    options.BackchannelHttpHandler = new NonDisposingHandler(authority);
                });
                services.PostConfigure<OpenIdConnectOptions>(OpenIdConnectDefaults.AuthenticationScheme, options =>
                {
                    var originalRemoteFailure = options.Events.OnRemoteFailure;
                    options.Events.OnRemoteFailure = context =>
                    {
                        authority.LastFailure = context.Failure?.ToString();
                        return originalRemoteFailure(context);
                    };
                });
                services.AddHttpClient(MemberAuthentication.FreshnessClientName)
                    .ConfigurePrimaryHttpMessageHandler(() => new NonDisposingHandler(authority));
            });
        });

    private static HttpClient CreateBrowserClient(WebApplicationFactory<Program> factory) =>
        factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
            AllowAutoRedirect = false,
            HandleCookies = true
        });

    private static async Task<Guid> SignInAndGetProfileIdAsync(
        HttpClient client,
        TestAuthorityHandler authority,
        string subject,
        string profileName,
        bool rememberMe)
    {
        using HttpResponseMessage challenge = await client.GetAsync("/");
        AssertOidcChallenge(challenge);
        var query = QueryHelpers.ParseQuery(challenge.Headers.Location!.Query);
        string state = query["state"].ToString();
        string nonce = query["nonce"].ToString();
        string code = authority.IssueAuthorizationCode(subject, profileName, rememberMe ? "yes" : "no", nonce);

        string callbackUrl = QueryHelpers.AddQueryString("/signin-oidc", new Dictionary<string, string?>
        {
            ["code"] = code,
            ["state"] = state
        });
        using HttpResponseMessage callback = await client.GetAsync(callbackUrl);
        Assert.Equal(HttpStatusCode.Redirect, callback.StatusCode);
        Assert.True(callback.Headers.Location?.OriginalString == "/",
            $"Expected '/' redirect, got '{callback.Headers.Location?.OriginalString}'. Failure: {authority.LastFailure}");

        string homeHtml = await client.GetStringAsync("/");
        var doc = await new HtmlParser().ParseDocumentAsync(homeHtml);
        string href = doc.QuerySelector("a[href*='/profiles/']")!.GetAttribute("href")!;
        return Guid.Parse(href.Split('/', StringSplitOptions.RemoveEmptyEntries).Last());
    }

    private static async Task<string> GetPrivacyTokenAsync(HttpClient client, Guid profileId)
    {
        string html = await client.GetStringAsync($"/profiles/{profileId}");
        var doc = await new HtmlParser().ParseDocumentAsync(html);
        return doc.QuerySelector("main input[name=__RequestVerificationToken]")!.GetAttribute("value")!;
    }

    private static Task<HttpResponseMessage> PostPrivacyAsync(
        HttpClient client, Guid profileId, string token, bool isPrivate)
    {
        var form = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = token,
            ["IsPrivate"] = isPrivate ? "true" : "false"
        });
        return client.PostAsync($"/profiles/{profileId}", form);
    }

    private static void AssertOidcChallenge(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.StartsWith($"{Authority}/connect/authorize", response.Headers.Location?.OriginalString);
    }

    private static int TicketCount(WebApplicationFactory<Program> factory) =>
        ((MemoryCache)factory.Services.GetRequiredService<IMemoryCache>()).Count;

    private static ClaimsPrincipal CreateMemberPrincipal(
        string? issuer, string subject, string? sessionVersion, string remember)
    {
        var claims = new List<Claim>
        {
            new("member", "true"),
            new("email_verified", "true"),
            new("sub", subject),
            new("member_remember", remember)
        };
        if (issuer != null) claims.Add(new("iss", issuer));
        if (sessionVersion != null) claims.Add(new("member_session_version", sessionVersion));
        return new ClaimsPrincipal(new ClaimsIdentity(claims, "test"));
    }

    private enum AuthorityOutageMode { None, Http503, Timeout }

    private sealed class NonDisposingHandler(HttpMessageHandler inner) : DelegatingHandler(inner)
    {
        protected override void Dispose(bool disposing)
        {
            // Keep the shared TestAuthorityHandler alive across factory instances and handler rotations.
        }
    }

    private sealed class TestAuthorityHandler : HttpMessageHandler
    {
        private readonly RSA rsa = RSA.Create(2048);
        private readonly RsaSecurityKey signingKey;
        private readonly ConcurrentDictionary<string, string> activeVersions = new(StringComparer.Ordinal);
        private readonly ConcurrentDictionary<string, PendingCode> pendingCodes = new(StringComparer.Ordinal);
        private readonly ConcurrentDictionary<string, byte> issuedClientTokens = new(StringComparer.Ordinal);

        private int sessionCheckCalls;
        public AuthorityOutageMode OutageMode { get; set; }
        public string? SessionCheckBodyOverride { get; set; }
        public string? LastFailure { get; set; }
        public int SessionCheckCalls => Volatile.Read(ref sessionCheckCalls);

        public TestAuthorityHandler()
        {
            signingKey = new RsaSecurityKey(rsa) { KeyId = "test-authority-key" };
        }

        public string RegisterMember(string subject)
        {
            string version = Guid.NewGuid().ToString("N");
            activeVersions[subject] = version;
            return version;
        }

        public string RotateMember(string subject)
        {
            string next = Guid.NewGuid().ToString("N");
            activeVersions[subject] = next;
            return next;
        }

        public string IssueAuthorizationCode(string subject, string profileName, string remember, string nonce)
        {
            string code = Guid.NewGuid().ToString("N");
            string version = activeVersions[subject];
            pendingCodes[code] = new PendingCode(subject, profileName, remember, version, nonce);
            return code;
        }

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken)
        {
            string path = request.RequestUri!.AbsolutePath;
            if (request.Method == HttpMethod.Get && path == "/.well-known/openid-configuration")
            {
                return JsonResponse(new
                {
                    issuer = Authority,
                    authorization_endpoint = $"{Authority}/connect/authorize",
                    token_endpoint = $"{Authority}/connect/token",
                    jwks_uri = $"{Authority}/.well-known/openid-configuration/jwks"
                });
            }

            if (request.Method == HttpMethod.Get && path == "/.well-known/openid-configuration/jwks")
            {
                JsonWebKey jwk = JsonWebKeyConverter.ConvertFromRSASecurityKey(signingKey);
                jwk.Use = "sig";
                jwk.Alg = SecurityAlgorithms.RsaSha256;
                return JsonResponse(new { keys = new[] { new { kty = jwk.Kty, use = jwk.Use, kid = jwk.Kid, alg = jwk.Alg, n = jwk.N, e = jwk.E } } });
            }

            if (request.Method == HttpMethod.Post && path == "/connect/token")
            {
                string formText = await request.Content!.ReadAsStringAsync(cancellationToken);
                var form = QueryHelpers.ParseQuery(formText);
                string grantType = form["grant_type"].ToString();
                if (grantType == "client_credentials")
                {
                    if (form["client_id"].ToString() != "marketconnect-member"
                        || form["client_secret"].ToString() != ClientSecret)
                        return new HttpResponseMessage(HttpStatusCode.Unauthorized);
                    string token = $"client-{Guid.NewGuid():N}";
                    issuedClientTokens[token] = 1;
                    return JsonResponse(new { access_token = token, token_type = "Bearer", expires_in = 3600 });
                }

                if (grantType == "authorization_code")
                {
                    string code = form["code"].ToString();
                    if (!pendingCodes.TryRemove(code, out PendingCode? pending))
                        return new HttpResponseMessage(HttpStatusCode.BadRequest);
                    string idToken = CreateIdToken(pending);
                    return JsonResponse(new
                    {
                        access_token = $"user-{Guid.NewGuid():N}",
                        id_token = idToken,
                        token_type = "Bearer",
                        expires_in = 3600
                    });
                }
            }

            if (request.Method == HttpMethod.Post && path == "/connect/member-session-check")
            {
                Interlocked.Increment(ref sessionCheckCalls);
                if (OutageMode == AuthorityOutageMode.Timeout)
                    throw new TaskCanceledException("Simulated timeout", new TimeoutException());
                if (OutageMode == AuthorityOutageMode.Http503)
                    return new HttpResponseMessage(HttpStatusCode.ServiceUnavailable);
                if (SessionCheckBodyOverride is { } overrideBody)
                    return new HttpResponseMessage(HttpStatusCode.OK)
                    {
                        Content = new StringContent(overrideBody, Encoding.UTF8, "application/json")
                    };

                if (request.Headers.Authorization is not { Scheme: "Bearer", Parameter: { } bearer }
                    || !issuedClientTokens.ContainsKey(bearer))
                    return new HttpResponseMessage(HttpStatusCode.Unauthorized);

                using JsonDocument body = JsonDocument.Parse(await request.Content!.ReadAsStringAsync(cancellationToken));
                string? issuer = body.RootElement.GetProperty("issuer").GetString();
                string? subject = body.RootElement.GetProperty("subject").GetString();
                string? sessionVersion = body.RootElement.GetProperty("sessionVersion").GetString();
                bool active = issuer == Authority
                    && subject != null
                    && activeVersions.TryGetValue(subject, out string? current)
                    && current == sessionVersion;
                return JsonResponse(new { active });
            }

            return new HttpResponseMessage(HttpStatusCode.NotFound);
        }

        private string CreateIdToken(PendingCode pending)
        {
            DateTimeOffset now = TimeProvider.System.GetUtcNow();
            var handler = new JwtSecurityTokenHandler();
            var claims = new Claim[]
            {
                new("sub", pending.Subject),
                new("iat", now.ToUnixTimeSeconds().ToString(), ClaimValueTypes.Integer64),
                new("nonce", pending.Nonce),
                new("member", "true"),
                new("email_verified", "true"),
                new("profile_name", pending.ProfileName),
                new("name", pending.ProfileName),
                new("email", $"{pending.Subject}@example.test"),
                new("member_remember", pending.Remember),
                new("member_session_version", pending.SessionVersion)
            };
            var jwt = new JwtSecurityToken(
                issuer: Authority,
                audience: "marketconnect-member",
                claims: claims,
                notBefore: now.UtcDateTime.AddMinutes(-1),
                expires: now.UtcDateTime.AddMinutes(5),
                signingCredentials: new SigningCredentials(signingKey, SecurityAlgorithms.RsaSha256));
            return handler.WriteToken(jwt);
        }

        private static HttpResponseMessage JsonResponse(object value) =>
            new(HttpStatusCode.OK)
            {
                Content = new StringContent(JsonSerializer.Serialize(value), Encoding.UTF8, "application/json")
            };

        protected override void Dispose(bool disposing)
        {
            if (disposing) rsa.Dispose();
            base.Dispose(disposing);
        }

        private sealed record PendingCode(
            string Subject,
            string ProfileName,
            string Remember,
            string SessionVersion,
            string Nonce);
    }
}
