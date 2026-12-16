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
builder.Services.AddHostedService<ReviewClock>();
builder.Services.AddHostedService<DraftCleanup>();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped<ProfilePrivacy>();
builder.Services.AddScoped<ProfileDenialWriter>();
builder.Services.AddOptions<MarketConnect.Domain.ModerationOptions>()
    .Bind(builder.Configuration.GetSection(MarketConnect.Domain.ModerationOptions.SectionName))
    .Validate(o => o.CaseRetentionYears >= 1 && o.SuspensionRetentionYears >= 1 && !string.IsNullOrWhiteSpace(o.SupportContactUrl),
        "Moderation retention years must be at least 1 and SupportContactUrl must be configured.")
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
app.Use(async (context, next) =>
{
    context.Response.Headers.CacheControl = "no-store";
    await next();
});
app.UseAuthentication();
app.UseAuthorization();
app.MapGet("/signin-unavailable", () => Results.Content(
    "<h1>Sign-in unavailable</h1><a href='/'>Try signing in again</a>", "text/html", statusCode: 503)).AllowAnonymous();
app.MapRazorPages();
app.MapDefaultEndpoints();
app.Run();

public partial class Program;
