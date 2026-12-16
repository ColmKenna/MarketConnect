using System.Net;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Policy;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;

namespace MarketConnect.App;

public static class MemberAuthentication
{
    public const string FreshnessClientName = "MemberSessionFreshness";
    internal const string SessionOutageItemKey = "MarketConnect.MemberSessionOutage";
    private const string StaleCallbackItemKey = "MarketConnect.MemberStaleCallback";

    public static bool IsMember(ClaimsPrincipal member) =>
        member.HasClaim("member", "true") && member.HasClaim("email_verified", "true")
        && !string.IsNullOrEmpty(member.FindFirst("sub")?.Value);

    public static bool TryGetSession(ClaimsPrincipal? member, out MemberSession session)
    {
        session = default;
        if (member == null || !IsMember(member))
            return false;

        string? issuer = member.FindFirst("iss")?.Value;
        string? subject = member.FindFirst("sub")?.Value;
        string? version = member.FindFirst("member_session_version")?.Value;
        if (string.IsNullOrWhiteSpace(issuer)
            || string.IsNullOrWhiteSpace(subject)
            || !Guid.TryParse(version, out Guid parsed)
            || parsed == Guid.Empty)
            return false;

        session = new MemberSession(issuer, subject, parsed.ToString("N"));
        return true;
    }

    public static void AddMemberAuthentication(this WebApplicationBuilder builder)
    {
#pragma warning disable EXTEXP0001
        builder.Services.AddHttpClient(FreshnessClientName)
            .RemoveAllResilienceHandlers();
#pragma warning restore EXTEXP0001
        builder.Services.AddSingleton<HttpMemberSessionFreshness>();
        builder.Services.AddSingleton<IAuthorizationMiddlewareResultHandler, MemberSessionOutageAuthorizationHandler>();

        builder.Services.AddAuthentication(options =>
        {
            options.DefaultScheme = CookieAuthenticationDefaults.AuthenticationScheme;
            options.DefaultChallengeScheme = OpenIdConnectDefaults.AuthenticationScheme;
        }).AddCookie(options =>
        {
            options.Cookie.Name = "__Host-MarketConnect.Member";
            options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
            options.SlidingExpiration = false;
            options.ExpireTimeSpan = TimeSpan.FromDays(30);
            options.Events.OnValidatePrincipal = async context =>
            {
                if (!TryGetSession(context.Principal, out MemberSession session))
                {
                    context.RejectPrincipal();
                    await context.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
                    return;
                }

                // Signing out only ever removes the member's own session, so it must not depend on the
                // identity host being reachable to confirm the session is still current.
                if (context.HttpContext.GetEndpoint()?.Metadata.GetMetadata<SkipMemberSessionFreshnessAttribute>() != null)
                {
                    context.ShouldRenew = false;
                    return;
                }

                HttpMemberSessionFreshness freshness = context.HttpContext.RequestServices
                    .GetRequiredService<HttpMemberSessionFreshness>();
                MemberSessionState state = await freshness.CheckAsync(session, context.HttpContext.RequestAborted);
                switch (state)
                {
                    case MemberSessionState.Active:
                        context.ShouldRenew = false;
                        break;
                    case MemberSessionState.Inactive:
                        context.RejectPrincipal();
                        await context.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
                        break;
                    default:
                        context.RejectPrincipal();
                        context.HttpContext.Items[SessionOutageItemKey] = true;
                        break;
                }
            };
        }).AddOpenIdConnect(options =>
        {
            options.Authority = builder.Configuration["Identity:Authority"];
            options.ClientId = "marketconnect-member";
            options.ClientSecret = builder.Configuration["Identity:ClientSecret"];
            options.ResponseType = OpenIdConnectResponseType.Code;
            options.UsePkce = true;
            options.MapInboundClaims = false;
            // The default OIDC claim actions drop the issuer after token validation.
            options.ClaimActions.Remove("iss");
            options.Scope.Clear();
            options.Scope.Add("openid");
            options.Scope.Add("sharing_profile");
            options.Prompt = "login";
            options.SaveTokens = true;
            options.Events.OnTokenValidated = async context =>
            {
                if (context.Principal!.Identity is ClaimsIdentity identity && !identity.HasClaim(c => c.Type == "iss"))
                    identity.AddClaim(new Claim("iss", context.SecurityToken.Issuer));

                if (!TryGetSession(context.Principal, out MemberSession session))
                {
                    context.Fail("A confirmed member account is required.");
                    return;
                }

                HttpMemberSessionFreshness freshness = context.HttpContext.RequestServices
                    .GetRequiredService<HttpMemberSessionFreshness>();
                MemberSessionState state = await freshness.CheckAsync(session, context.HttpContext.RequestAborted);
                if (state == MemberSessionState.Inactive)
                {
                    context.HttpContext.Items[StaleCallbackItemKey] = true;
                    context.Fail("The member session is no longer active.");
                    return;
                }

                if (state == MemberSessionState.Unavailable)
                {
                    context.Fail("Member session status could not be verified.");
                    return;
                }

                context.Properties!.IsPersistent = context.Principal!.HasClaim("member_remember", "yes");
                context.Properties.AllowRefresh = false;
                TimeProvider clock = context.HttpContext.RequestServices.GetRequiredService<TimeProvider>();
                context.Properties.ExpiresUtc = clock.GetUtcNow().AddDays(30);
            };
            options.Events.OnRedirectToIdentityProvider = context =>
            {
                if (!HttpMethods.IsGet(context.Request.Method))
                    context.Properties.RedirectUri = "/";
                return Task.CompletedTask;
            };
            options.Events.OnTicketReceived = JoinReturn.OnTicketReceived;
            options.Events.OnRedirectToIdentityProviderForSignOut = context =>
            {
                if (context.Properties.Items.Remove("member_logout_hint", out var hint))
                    context.ProtocolMessage.IdTokenHint = hint;
                return Task.CompletedTask;
            };
            options.Events.OnRemoteFailure = context =>
            {
                context.HandleResponse();
                bool stale = context.HttpContext.Items.ContainsKey(StaleCallbackItemKey)
                    || IsInvalidGrant(context.Failure)
                    || IsInvalidGrant(context.Failure?.InnerException);
                context.Response.Redirect(stale ? "/" : "/signin-unavailable");
                return Task.CompletedTask;
            };
        });
        builder.Services.AddSingleton(TimeProvider.System);
        builder.Services.AddMemoryCache();
        builder.Services.AddSingleton<MemberTickets>();
        builder.Services.AddSingleton<JoinReturn>();
        builder.Services.AddOptions<CookieAuthenticationOptions>(CookieAuthenticationDefaults.AuthenticationScheme)
            .Configure<MemberTickets>((options, store) => options.SessionStore = store);
        builder.Services.AddRazorPages(options => options.Conventions.AuthorizeFolder("/"));
    }

    private static bool IsInvalidGrant(Exception? exception) =>
        exception is OpenIdConnectProtocolException
        && exception.Message.Contains("invalid_grant", StringComparison.OrdinalIgnoreCase);
}

/// <summary>
/// Marks an endpoint whose only effect is to end the caller's own member session. The cookie principal is
/// accepted there without the remote freshness check, so sign-out keeps working while the check is unavailable.
/// </summary>
[AttributeUsage(AttributeTargets.Class)]
public sealed class SkipMemberSessionFreshnessAttribute : Attribute;

internal sealed class MemberSessionOutageAuthorizationHandler : IAuthorizationMiddlewareResultHandler
{
    private readonly AuthorizationMiddlewareResultHandler defaultHandler = new();

    public async Task HandleAsync(
        RequestDelegate next,
        HttpContext context,
        AuthorizationPolicy policy,
        PolicyAuthorizationResult authorizeResult)
    {
        if (authorizeResult.Challenged && context.Items.ContainsKey(MemberAuthentication.SessionOutageItemKey))
        {
            context.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
            context.Response.Headers.CacheControl = "no-store";
            context.Response.ContentType = "text/html";
            string retryHref = HttpMethods.IsGet(context.Request.Method)
                ? WebUtility.HtmlEncode($"{context.Request.PathBase}{context.Request.Path}{context.Request.QueryString}")
                : "/";
            await context.Response.WriteAsync(
                $"<h1>MarketConnect is temporarily unavailable</h1><a href='{retryHref}'>Try again</a>",
                context.RequestAborted);
            return;
        }

        await defaultHandler.HandleAsync(next, context, policy, authorizeResult);
    }
}
