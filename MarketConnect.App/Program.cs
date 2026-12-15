using Microsoft.EntityFrameworkCore;
using MarketConnect.Data;
using MarketConnect.App;

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);
builder.AddServiceDefaults();
builder.AddMemberAuthentication();
builder.Services.AddScoped<SharingProfiles>();
builder.Services.AddScoped<ProfilePrivacy>();
builder.AddSqlServerDbContext<MarketConnectDbContext>("MarketConnectDb");

WebApplication app = builder.Build();
if (app.Environment.IsDevelopment())
{
    await using var scope = app.Services.CreateAsyncScope();
    await scope.ServiceProvider.GetRequiredService<MarketConnectDbContext>().Database.MigrateAsync();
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
