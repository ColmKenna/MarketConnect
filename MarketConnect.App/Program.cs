using MarketConnect.Data;

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);
builder.AddServiceDefaults();
builder.AddSqlServerDbContext<MarketConnectDbContext>("MarketConnectDb");

WebApplication app = builder.Build();
app.MapDefaultEndpoints();
app.Run();
