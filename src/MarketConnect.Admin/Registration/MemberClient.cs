using System.Security.Claims;
using System.Text.Json;
using Duende.IdentityServer.AspNetIdentity;
using Duende.IdentityServer.EntityFramework.DbContexts;
using Duende.IdentityServer.EntityFramework.Mappers;
using Duende.IdentityServer.Extensions;
using Duende.IdentityServer.Models;
using Duende.IdentityServer.Services;
using Duende.IdentityServer.Validation;
using MarketConnect.Admin.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace MarketConnect.Admin.Registration;

public static class MemberClient
{
    public const string Id = "marketconnect-member";
    public const string Scope = "sharing_profile";
    public const string SessionVersionClaim = "member_session_version";
    public const string SessionFreshnessScope = "member_session_freshness";
    public const string InternalIdentityAudience = "marketconnect-identity-internal";
    public const string SessionCheckPath = "/connect/member-session-check";

    public static async Task SeedAsync(ConfigurationDbContext db, string origin, string secret)
    {
        if (!Uri.TryCreate(origin, UriKind.Absolute, out var uri) || uri.Scheme != "https"
            || origin.TrimEnd('/') != uri.GetLeftPart(UriPartial.Authority))
            throw new InvalidOperationException("Set Clients:MemberUri to the HTTPS member origin.");
        origin = origin.TrimEnd('/');
        if (!await db.IdentityResources.AnyAsync(r => r.Name == Scope))
        {
            var resource = new IdentityResource(Scope, "Sharing profile",
                new[] { "member", "profile_name", "name", "email", "email_verified", "member_remember", SessionVersionClaim });
            db.IdentityResources.Add(resource.ToEntity());
        }

        var sharing = await db.IdentityResources.Include(r => r.UserClaims).SingleOrDefaultAsync(r => r.Name == Scope);
        if (sharing != null)
        {
            foreach (string claimType in new[] { "member_remember", SessionVersionClaim })
                if (sharing.UserClaims.All(claim => claim.Type != claimType))
                    sharing.UserClaims.Add(new() { Type = claimType });
        }

        if (!await db.ApiScopes.AnyAsync(s => s.Name == SessionFreshnessScope))
            db.ApiScopes.Add(new ApiScope(SessionFreshnessScope, "Member session freshness").ToEntity());

        var internalApi = await db.ApiResources.Include(r => r.Scopes)
            .SingleOrDefaultAsync(r => r.Name == InternalIdentityAudience);
        if (internalApi == null)
        {
            var apiResource = new ApiResource(InternalIdentityAudience, "MarketConnect internal identity API")
            {
                Scopes = { SessionFreshnessScope }
            };
            db.ApiResources.Add(apiResource.ToEntity());
        }
        else if (internalApi.Scopes.All(s => s.Scope != SessionFreshnessScope))
            internalApi.Scopes.Add(new() { Scope = SessionFreshnessScope });

        var existingClient = await db.Clients
            .Include(c => c.AllowedGrantTypes)
            .Include(c => c.AllowedScopes)
            .SingleOrDefaultAsync(c => c.ClientId == Id);
        if (existingClient == null)
        {
            var client = new Client
            {
                ClientId = Id, ClientName = "MarketConnect", AllowedGrantTypes = GrantTypes.CodeAndClientCredentials,
                RequirePkce = true, RequireConsent = false, AlwaysIncludeUserClaimsInIdToken = true,
                AllowedScopes = { "openid", Scope, SessionFreshnessScope },
                ClientSecrets = { new Secret(secret.Sha256()) },
                RedirectUris = { origin + "/signin-oidc" },
                PostLogoutRedirectUris = { origin + "/signout-callback-oidc" }
            };
            db.Clients.Add(client.ToEntity());
        }
        else
        {
            if (existingClient.AllowedGrantTypes.All(g => g.GrantType != GrantType.ClientCredentials))
                existingClient.AllowedGrantTypes.Add(new() { GrantType = GrantType.ClientCredentials });
            if (existingClient.AllowedScopes.All(s => s.Scope != SessionFreshnessScope))
                existingClient.AllowedScopes.Add(new() { Scope = SessionFreshnessScope });
        }

        await db.SaveChangesAsync();
    }

    public static void MapMemberSessionCheck(this IEndpointRouteBuilder endpoints) =>
        endpoints.MapPost(SessionCheckPath, async (
            HttpContext httpContext,
            ITokenValidator tokenValidator,
            IIssuerNameService issuerNameService,
            MemberAccess access,
            CancellationToken ct) =>
        {
            httpContext.Response.Headers.CacheControl = "no-store";

            string? authHeader = httpContext.Request.Headers.Authorization.ToString();
            if (string.IsNullOrWhiteSpace(authHeader)
                || !authHeader.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
            {
                httpContext.Response.Headers.WWWAuthenticate = "Bearer";
                return Results.Unauthorized();
            }

            string token = authHeader["Bearer ".Length..].Trim();
            if (string.IsNullOrEmpty(token))
            {
                httpContext.Response.Headers.WWWAuthenticate = "Bearer";
                return Results.Unauthorized();
            }

            TokenValidationResult validation = await tokenValidator.ValidateAccessTokenAsync(token, null, ct);
            if (validation.IsError || validation.Claims == null)
            {
                httpContext.Response.Headers.WWWAuthenticate = "Bearer";
                return Results.Unauthorized();
            }

            if (!IsAuthorizedFreshnessCaller(validation.Claims))
                return Results.StatusCode(StatusCodes.Status403Forbidden);

            MemberSessionCheckRequest? body;
            try
            {
                body = await httpContext.Request.ReadFromJsonAsync<MemberSessionCheckRequest>(ct);
            }
            catch (JsonException)
            {
                return Results.BadRequest();
            }

            if (body == null)
                return Results.BadRequest();

            string expectedIssuer = await issuerNameService.GetCurrentAsync(ct);
            bool active = await access.IsSessionActiveAsync(
                expectedIssuer, body.Issuer, body.Subject, body.SessionVersion, ct);
            return Results.Ok(new MemberSessionCheckResponse(active));
        }).AllowAnonymous().ExcludeFromDescription();

    private static bool IsAuthorizedFreshnessCaller(IEnumerable<Claim> claims)
    {
        bool hasSub = false;
        bool hasClient = false;
        bool hasAudience = false;
        bool hasScope = false;

        foreach (Claim claim in claims)
        {
            if (claim.Type == "sub")
                hasSub = true;
            else if (claim.Type == "client_id" && claim.Value == Id)
                hasClient = true;
            else if (claim.Type == "aud" && claim.Value == InternalIdentityAudience)
                hasAudience = true;
            else if (claim.Type == "scope"
                     && claim.Value.Split(' ', StringSplitOptions.RemoveEmptyEntries)
                         .Contains(SessionFreshnessScope, StringComparer.Ordinal))
                hasScope = true;
        }

        return !hasSub && hasClient && hasAudience && hasScope;
    }

    private sealed record MemberSessionCheckRequest(string? Issuer, string? Subject, string? SessionVersion);
    private sealed record MemberSessionCheckResponse(bool Active);
}

public sealed class MemberProfileService(UserManager<ApplicationUser> users,
    IUserClaimsPrincipalFactory<ApplicationUser> claims, ILogger<ProfileService<ApplicationUser>> logger,
    TimeProvider clock)
    : ProfileService<ApplicationUser>(users, claims, logger)
{
    public override async Task IsActiveAsync(IsActiveContext context, CancellationToken cancellationToken)
    {
        if (context.Application is not Client { ClientId: MemberClient.Id })
        {
            await base.IsActiveAsync(context, cancellationToken);
            return;
        }

        string? subjectId = context.Subject.GetSubjectId();
        string? boundVersion = context.Subject.FindFirst(MemberClient.SessionVersionClaim)?.Value;
        if (string.IsNullOrEmpty(subjectId) || string.IsNullOrEmpty(boundVersion))
        {
            context.IsActive = false;
            return;
        }

        ApplicationUser? user = await UserManager.FindByIdAsync(subjectId);
        context.IsActive = user is { EmailConfirmed: true, RegistrationConsentUtc: not null, Email: not null, SessionVersion: { } current }
            && !(user.LockoutEnd > clock.GetUtcNow())
            && string.Equals(boundVersion, current.ToString("N"), StringComparison.Ordinal);
    }

    public override async Task GetProfileDataAsync(ProfileDataRequestContext context, CancellationToken cancellationToken)
    {
        if (context.Application is not Client { ClientId: MemberClient.Id })
        {
            await base.GetProfileDataAsync(context, cancellationToken);
            return;
        }

        var user = await UserManager.FindByIdAsync(context.Subject.GetSubjectId());
        string? boundVersion = context.Subject.FindFirst(MemberClient.SessionVersionClaim)?.Value;
        if (string.IsNullOrEmpty(boundVersion)
            || user is not { EmailConfirmed: true, RegistrationConsentUtc: not null, Email: not null, SessionVersion: { } current }
            || user.LockoutEnd > clock.GetUtcNow()
            || !string.Equals(boundVersion, current.ToString("N"), StringComparison.Ordinal))
            return;

        context.AddRequestedClaims(new Claim[]
        {
            new("member", "true"), new("profile_name", user.ProfileNameSeed ?? ""),
            new("member_remember", context.Subject.FindFirst("member_remember")?.Value ?? "no"),
            new(MemberClient.SessionVersionClaim, boundVersion),
            new("name", user.FullName ?? ""), new("email", user.Email), new("email_verified", "true")
        });
    }
}
