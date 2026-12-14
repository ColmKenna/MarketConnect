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
        }).AddOpenIdConnect(options =>
        {
            options.Authority = builder.Configuration["Identity:Authority"];
            options.ClientId = "marketconnect-member";
            options.ClientSecret = builder.Configuration["Identity:ClientSecret"];
            options.ResponseType = OpenIdConnectResponseType.Code;
            options.UsePkce = true;
            options.MapInboundClaims = false;
            options.Scope.Clear();
            options.Scope.Add("openid");
            options.Scope.Add("sharing_profile");
            options.Prompt = "login";
            options.Events.OnTokenValidated = context =>
            {
                if (!IsMember(context.Principal!))
                    context.Fail("A confirmed member account is required.");
                return Task.CompletedTask;
            };
            options.Events.OnRemoteFailure = context =>
            {
                context.HandleResponse();
                context.Response.Redirect("/signin-unavailable");
                return Task.CompletedTask;
            };
        });
        builder.Services.AddRazorPages(options => options.Conventions.AuthorizeFolder("/"));
    }
}
