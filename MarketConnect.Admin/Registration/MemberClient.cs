using System.Security.Claims;
using Duende.IdentityServer.AspNetIdentity;
using Duende.IdentityServer.EntityFramework.DbContexts;
using Duende.IdentityServer.EntityFramework.Mappers;
using Duende.IdentityServer.Extensions;
using Duende.IdentityServer.Models;
using MarketConnect.Admin.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace MarketConnect.Admin.Registration;

public static class MemberClient
{
    public const string Id = "marketconnect-member";
    public const string Scope = "sharing_profile";

    public static async Task SeedAsync(ConfigurationDbContext db, string origin, string secret)
    {
        if (!Uri.TryCreate(origin, UriKind.Absolute, out var uri) || uri.Scheme != "https"
            || origin.TrimEnd('/') != uri.GetLeftPart(UriPartial.Authority))
            throw new InvalidOperationException("Set Clients:MemberUri to the HTTPS member origin.");
        origin = origin.TrimEnd('/');
        if (!await db.IdentityResources.AnyAsync(r => r.Name == Scope))
        {
            var resource = new IdentityResource(Scope, "Sharing profile",
                new[] { "member", "profile_name", "name", "email", "email_verified", "member_remember" });
            db.IdentityResources.Add(resource.ToEntity());
        }

        var sharing = await db.IdentityResources.Include(r => r.UserClaims).SingleOrDefaultAsync(r => r.Name == Scope);
        if (sharing != null && sharing.UserClaims.All(claim => claim.Type != "member_remember"))
            sharing.UserClaims.Add(new() { Type = "member_remember" });

        if (!await db.Clients.AnyAsync(c => c.ClientId == Id))
        {
            var client = new Client
            {
                ClientId = Id, ClientName = "MarketConnect", AllowedGrantTypes = GrantTypes.Code,
                RequirePkce = true, RequireConsent = false, AlwaysIncludeUserClaimsInIdToken = true,
                AllowedScopes = { "openid", Scope }, ClientSecrets = { new Secret(secret.Sha256()) },
                RedirectUris = { origin + "/signin-oidc" },
                PostLogoutRedirectUris = { origin + "/signout-callback-oidc" }
            };
            db.Clients.Add(client.ToEntity());
        }
        await db.SaveChangesAsync();
    }
}

public sealed class MemberProfileService(UserManager<ApplicationUser> users,
    IUserClaimsPrincipalFactory<ApplicationUser> claims, ILogger<ProfileService<ApplicationUser>> logger)
    : ProfileService<ApplicationUser>(users, claims, logger)
{
    public override async Task GetProfileDataAsync(ProfileDataRequestContext context, CancellationToken cancellationToken)
    {
        if (context.Application is not Client { ClientId: MemberClient.Id })
        {
            await base.GetProfileDataAsync(context, cancellationToken);
            return;
        }

        var user = await UserManager.FindByIdAsync(context.Subject.GetSubjectId());
        if (user is not { EmailConfirmed: true, RegistrationConsentUtc: not null, Email: not null }) return;
        context.AddRequestedClaims(new Claim[]
        {
            new("member", "true"), new("profile_name", user.ProfileNameSeed ?? ""),
            new("member_remember", context.Subject.FindFirst("member_remember")?.Value ?? "no"),
            new("name", user.FullName ?? ""), new("email", user.Email), new("email_verified", "true")
        });
    }
}
