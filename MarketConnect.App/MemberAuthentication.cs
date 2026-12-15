using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using System.Security.Claims;

namespace MarketConnect.App;

public static class MemberAuthentication
{
    public static bool IsMember(ClaimsPrincipal member) =>
        member.HasClaim("member", "true") && member.HasClaim("email_verified", "true")
        && !string.IsNullOrEmpty(member.FindFirst("sub")?.Value);

    public static void AddMemberAuthentication(this WebApplicationBuilder builder)
    {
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
            options.Events.OnTokenValidated = context =>
            {
                if (context.Principal!.Identity is ClaimsIdentity identity && !identity.HasClaim(c => c.Type == "iss"))
                    identity.AddClaim(new Claim("iss", context.SecurityToken.Issuer));
                if (!IsMember(context.Principal!))
                    context.Fail("A confirmed member account is required.");
                context.Properties!.IsPersistent = context.Principal!.HasClaim("member_remember", "yes");
                context.Properties.AllowRefresh = false;
                context.Properties.ExpiresUtc = context.Options.TimeProvider!.GetUtcNow().AddDays(30);
                return Task.CompletedTask;
            };
            options.Events.OnRedirectToIdentityProvider = context =>
            {
                if (!HttpMethods.IsGet(context.Request.Method))
                    context.Properties.RedirectUri = "/";
                return Task.CompletedTask;
            };
            options.Events.OnRedirectToIdentityProviderForSignOut = context =>
            {
                if (context.Properties.Items.Remove("member_logout_hint", out var hint))
                    context.ProtocolMessage.IdTokenHint = hint;
                return Task.CompletedTask;
            };
            options.Events.OnRemoteFailure = context =>
            {
                context.HandleResponse();
                context.Response.Redirect("/signin-unavailable");
                return Task.CompletedTask;
            };
        });
        builder.Services.AddSingleton(TimeProvider.System);
        builder.Services.AddMemoryCache();
        builder.Services.AddSingleton<MemberTickets>();
        builder.Services.AddOptions<CookieAuthenticationOptions>(CookieAuthenticationDefaults.AuthenticationScheme)
            .Configure<MemberTickets>((options, store) => options.SessionStore = store);
        builder.Services.AddRazorPages(options => options.Conventions.AuthorizeFolder("/"));
    }
}
