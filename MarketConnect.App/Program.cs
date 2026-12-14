using MarketConnect.Data;
using MarketConnect.App;

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);
builder.AddServiceDefaults();
builder.AddMemberAuthentication();
builder.AddSqlServerDbContext<MarketConnectDbContext>("MarketConnectDb");

WebApplication app = builder.Build();
app.UseExceptionHandler("/signin-unavailable");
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
