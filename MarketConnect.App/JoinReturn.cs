using System.Text.Json;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.DataProtection;

namespace MarketConnect.App;

// Remembers, for one browser, the listing a Visitor wanted to request while they register or sign in on the
// identity host, and where they were browsing. The cookie never holds a URL that is followed as given: the
// request path is rebuilt from the listing id, and the browsing URL is used only if it is local.
public sealed class JoinReturn(IDataProtectionProvider protection, TimeProvider clock)
{
    public const string CookieName = "__Host-MarketConnect.JoinReturn";
    public const string Purpose = "Join.Return.v1";
    public static readonly TimeSpan Lifetime = TimeSpan.FromHours(24);
    private static readonly TimeSpan ClockSkew = TimeSpan.FromMinutes(1);
    private readonly IDataProtector protector = protection.CreateProtector(Purpose);

    public sealed record Target(Guid ListingId, string? Back)
    {
        public string RequestPath => RequestPathFor(ListingId);
    }

    private sealed record Payload(Guid L, string? B, long T);

    public static string RequestPathFor(Guid listingId) => $"/Listings/Request/{listingId}";

    // The same rule as IUrlHelper.IsLocalUrl, without the "~/" form: one leading slash, not "//" or "/\",
    // and no control characters.
    public static bool IsLocal(string? url) =>
        !string.IsNullOrEmpty(url) && url[0] == '/'
        && (url.Length == 1 || (url[1] != '/' && url[1] != '\\'))
        && !url.Any(char.IsControl);

    public void Set(HttpResponse response, Guid listingId, string? back)
    {
        var payload = new Payload(listingId, IsLocal(back) ? back : null, clock.GetUtcNow().ToUnixTimeSeconds());
        response.Cookies.Append(CookieName, protector.Protect(JsonSerializer.Serialize(payload)), Options(Lifetime));
    }

    // Null when the cookie is missing, altered, protected for another purpose, older than a day or malformed.
    public Target? Read(HttpRequest request)
    {
        if (!request.Cookies.TryGetValue(CookieName, out var value) || string.IsNullOrEmpty(value)) return null;
        try
        {
            var payload = JsonSerializer.Deserialize<Payload>(protector.Unprotect(value));
            if (payload == null || payload.L == Guid.Empty) return null;
            var age = clock.GetUtcNow() - DateTimeOffset.FromUnixTimeSeconds(payload.T);
            if (age > Lifetime || age < -ClockSkew) return null;
            return new Target(payload.L, IsLocal(payload.B) ? payload.B : null);
        }
        catch (Exception ex) when (ex is System.Security.Cryptography.CryptographicException or JsonException)
        {
            return null;
        }
    }

    public static void Clear(HttpResponse response) => response.Cookies.Delete(CookieName, Options(null));

    private static CookieOptions Options(TimeSpan? maxAge) => new()
    {
        Path = "/",
        Secure = true,
        HttpOnly = true,
        SameSite = SameSiteMode.Lax,
        IsEssential = true,
        MaxAge = maxAge
    };

    // Sign-in completion. Registration ends with the identity host sending the new Member to the home page,
    // so only a sign-in that was going home is sent on to the stored request form. A sign-in already headed
    // somewhere (the request form's own challenge, or any other page) keeps its destination. The cookie is
    // removed either way, so it is used at most once.
    public static Task OnTicketReceived(TicketReceivedContext context)
    {
        if (!context.Request.Cookies.ContainsKey(CookieName)) return Task.CompletedTask;
        var target = context.HttpContext.RequestServices.GetRequiredService<JoinReturn>().Read(context.Request);
        Clear(context.Response);
        if (target != null && context.ReturnUri == "/") context.ReturnUri = target.RequestPath;
        return Task.CompletedTask;
    }
}
