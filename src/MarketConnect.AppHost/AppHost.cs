// Secrets required before `dotnet run` will succeed. Run these from the AppHost directory:
//
//   dotnet user-secrets set "Parameters:sql-password"            "<a strong SQL Server SA password>"
//   dotnet user-secrets set "Parameters:razor-client-secret"     "<a random secret string>"
//   dotnet user-secrets set "Parameters:blazor-client-secret"    "<a random secret string>"
//   dotnet user-secrets set "Parameters:member-client-secret"    "<a random secret string>"
//   dotnet user-secrets set "Parameters:seed-sysadmin-password"  "<a strong password>"
//   dotnet user-secrets set "Parameters:seed-test-user-password" "<a strong password>"
//
// Set "Registration:Enabled" to true in AppHost configuration to enable the
// development-only registration form and its Mailpit inbox.

using Microsoft.Extensions.Configuration;

IDistributedApplicationBuilder builder = DistributedApplication.CreateBuilder(args);

int? sqlPort = builder.Configuration.GetValue<int?>("SqlServer:Port");

if (string.IsNullOrEmpty(builder.Configuration["Parameters:sql-password"]))
    throw new InvalidOperationException(
        "Missing required secret 'Parameters:sql-password'. Set it with: " +
        "dotnet user-secrets set \"Parameters:sql-password\" \"<password>\" (run from AppHost).");

IResourceBuilder<ParameterResource> sqlPassword = builder.AddParameter("sql-password", true);
IResourceBuilder<ParameterResource> razorClientSecret = builder.AddParameter("razor-client-secret", true);
IResourceBuilder<ParameterResource> blazorClientSecret = builder.AddParameter("blazor-client-secret", true);
IResourceBuilder<ParameterResource> sysAdminPassword = builder.AddParameter("seed-sysadmin-password", true);
IResourceBuilder<ParameterResource> testUserPassword = builder.AddParameter("seed-test-user-password", true);

IResourceBuilder<SqlServerServerResource> sqlServer = builder.AddSqlServer("sqlserver", sqlPassword, sqlPort)
    // Pin the image so the AppHost runs the same SQL Server as the
    // Testcontainers suite (Task02SqlServerFactory). An existing 2022 data volume is upgraded in place
    // on first start and cannot be opened by 2022 again.
    .WithImageTag("2025-latest")
    .WithDataVolume();

IResourceBuilder<SqlServerDatabaseResource> identityDb = sqlServer.AddDatabase("IdentityDb");
IResourceBuilder<SqlServerDatabaseResource> identityConfigDb = sqlServer.AddDatabase("IdentityConfigDb");
IResourceBuilder<SqlServerDatabaseResource> identityOperationalDb = sqlServer.AddDatabase("IdentityOperationalDb");

var identityServer = builder.AddDotnetProject("identityserver", "../MarketConnect.Admin/MarketConnect.Admin.csproj")
    .WithReference(identityDb)
    .WithReference(identityConfigDb)
    .WithReference(identityOperationalDb)
    .WaitFor(sqlServer)
    .WithHttpsEndpoint(5001, name: "https")
    .WithEnvironment("Clients__RazorClientUri", "https://localhost:5001")
    .WithEnvironment("Clients__BlazorClientUri", "https://localhost:5002")
    .WithEnvironment("Clients__RazorSecret", razorClientSecret)
    .WithEnvironment("Clients__BlazorSecret", blazorClientSecret)
    .WithEnvironment("Seed__SysAdminPassword", sysAdminPassword)
    .WithEnvironment("Seed__TestUserPassword", testUserPassword);

var memberSecret = builder.AddParameter("member-client-secret", secret: true);
identityServer.WithEnvironment("Clients__MemberSecret", memberSecret)
    .WithEnvironment("Clients__MemberUri", "https://localhost:5010")
    .WithEnvironment("Registration__Authority", "https://localhost:5001");

if (builder.Configuration.GetValue<bool>("Registration:Enabled"))
{
    var mailpit = builder.AddContainer("registration-mail", "axllent/mailpit", "v1.27")
        .WithHttpEndpoint(targetPort: 8025, name: "inbox")
        .WithEndpoint(targetPort: 1025, scheme: "tcp", name: "smtp");
    identityServer.WithEnvironment("Registration__Enabled", "true")
        .WithEnvironment("Registration__MailEndpoint", mailpit.GetEndpoint("smtp"))
        .WaitFor(mailpit);
}

IResourceBuilder<SqlServerDatabaseResource> marketDb = sqlServer.AddDatabase("MarketConnectDb");

identityServer.WithReference(marketDb);

builder.AddDotnetProject("marketconnect-app", "../MarketConnect.App/MarketConnect.App.csproj")
    .WithEnvironment("Identity__Authority", "https://localhost:5001")
    .WithEnvironment("Identity__ClientSecret", memberSecret)
    .WaitFor(identityServer)
    .WithReference(marketDb)
    .WaitFor(sqlServer)
    .WithHttpsEndpoint(5010, name: "https");

builder.Build().Run();
