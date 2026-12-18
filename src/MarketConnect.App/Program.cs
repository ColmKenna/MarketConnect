using Microsoft.EntityFrameworkCore;
using MarketConnect.Data;
using MarketConnect.App;

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);
builder.AddServiceDefaults();
builder.AddMemberAuthentication();
builder.Services.AddScoped<SharingProfiles>();
builder.Services.AddScoped<Discovery>();
builder.Services.AddScoped<VerificationWorkflow>();
builder.Services.AddScoped<ModerationWorkflow>();
builder.Services.AddScoped<RequestWorkflow>();
builder.Services.AddScoped<ExchangeWorkflow>();
builder.Services.AddScoped<ReviewWorkflow>();
builder.Services.AddScoped<ListingWorkflow>();
builder.Services.AddHostedService<ReviewClock>();
builder.Services.AddHostedService<RequestClock>();
builder.Services.AddHostedService<ExchangeClock>();
builder.Services.AddHostedService<DraftCleanup>();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped<ProfilePrivacy>();
builder.Services.AddScoped<ProfileDenialWriter>();
builder.Services.AddOptions<MarketConnect.Domain.ModerationOptions>()
    .Bind(builder.Configuration.GetSection(MarketConnect.Domain.ModerationOptions.SectionName))
    .Validate(o => o.CaseRetentionYears >= 1 && o.SuspensionRetentionYears >= 1 &&
        Uri.TryCreate(o.SupportContactUrl, UriKind.Absolute, out var support) && support.Scheme is "https" or "mailto",
        "Moderation retention years must be at least 1 and SupportContactUrl must use HTTPS or mailto.")
    .ValidateOnStart();
builder.AddSqlServerDbContext<MarketConnectDbContext>("MarketConnectDb");

WebApplication app = builder.Build();
await using (var scope = app.Services.CreateAsyncScope())
{
    var db = scope.ServiceProvider.GetRequiredService<MarketConnectDbContext>();
    await ProfileSchema.EnsureReadyAsync(db, app.Environment.IsDevelopment(), app.Lifetime.ApplicationStopping);
}
app.UseExceptionHandler(handler => handler.Run(async context =>
{
    context.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
    context.Response.Headers.CacheControl = "no-store";
    context.Response.ContentType = "text/html";
    await context.Response.WriteAsync("<h1>MarketConnect is temporarily unavailable</h1><a href='/'>Try again</a>");
}));
app.UseStaticFiles();
app.Use(async (context, next) =>
{
    context.Response.Headers.CacheControl = "no-store";
    await next();
});
app.UseAuthentication();
app.UseAuthorization();
app.Use(async (context, next) =>
{
    // Check the matched page, including anonymous browsing routes, before binding any posted data.
    var page = context.GetEndpoint()?.Metadata.GetMetadata<Microsoft.AspNetCore.Mvc.RazorPages.PageActionDescriptor>();
    if (page?.ViewEnginePath is not ("/Logout" or "/Suspended" or "/Listings/Photo") &&
        MemberAuthentication.TryGetSession(context.User, out var session))
    {
        var db = context.RequestServices.GetRequiredService<MarketConnectDbContext>();
        var suspendedId = await db.Profiles.Where(p => p.Issuer == session.Issuer && p.Subject == session.Subject && p.Suspended)
            .Select(p => (Guid?)p.Id).SingleOrDefaultAsync(context.RequestAborted);
        // Wind-down access: only the exchange page, and only for the Member's own items tracked to their return.
        if (suspendedId is { } memberId && !(page?.ViewEnginePath == "/Exchanges/Details" &&
                Guid.TryParse(context.GetRouteValue("id")?.ToString(), out var exchangeId) &&
                await context.RequestServices.GetRequiredService<ExchangeWorkflow>()
                    .HasWindDownAccessAsync(memberId, exchangeId, context.RequestAborted)))
        {
            context.Response.Redirect(context.Request.PathBase + "/Suspended");
            return;
        }
    }
    await next();
});
app.MapGet("/signin-unavailable", () => Results.Content(
    "<h1>Sign-in unavailable</h1><a href='/'>Try signing in again</a>", "text/html", statusCode: 503)).AllowAnonymous();
app.MapRazorPages();
app.MapDefaultEndpoints();
app.Run();

public partial class Program;
