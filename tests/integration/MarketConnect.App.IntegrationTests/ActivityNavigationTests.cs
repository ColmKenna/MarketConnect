using System.Data;
using System.Data.Common;
using System.Security.Claims;
using System.Text.Encodings.Web;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using MarketConnect.App.Pages;
using MarketConnect.Data;
using MarketConnect.Domain;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace MarketConnect.App.Tests;

[Trait("Story", "US-0060")]
public sealed class ActivityNavigationTests(ProfileDatabase database) : IClassFixture<ProfileDatabase>
{
    [Fact, Trait("AC", "AC-11")]
    public async Task HistoricalListingAlertsFollowCurrentStateAndPrivateAlertsAreOwnerScoped()
    {
        await using var db = database.Open();
        var issuer = $"https://{Guid.NewGuid():N}.test";
        var owner = new SharingProfile { Issuer = issuer, Subject = "owner", ProfileName = "Owner" };
        var other = new SharingProfile { Issuer = issuer, Subject = "other", ProfileName = "Other" };
        var offer = new Listing { Owner = owner };
        db.AddRange(offer, other);
        await db.SaveChangesAsync();

        ActivityEntry Alert(ActivityTarget target, Guid? targetId = null, string? summary = null) =>
            new() { OwnerId = owner.Id, Target = target, TargetId = targetId, Summary = summary, At = DateTimeOffset.UtcNow };
        var listing = Alert(ActivityTarget.Listing, offer.Id, "Listing approved");
        var missing = Alert(ActivityTarget.ListingRemoval, Guid.NewGuid(), "Listing removed");
        var report = Alert(ActivityTarget.ReportOutcome, Guid.NewGuid(), "Your report was upheld and action was taken.");
        var warning = Alert(ActivityTarget.Warning, Guid.NewGuid(), "Formal warning: Please follow the guidelines.");
        var reinstated = Alert(ActivityTarget.Reinstatement, owner.Id);
        var verification = Alert(ActivityTarget.Verification);
        verification.CaseId = Guid.NewGuid();
        var moved = Alert(ActivityTarget.Verification);
        moved.Event = Notice.Moved;
        var overdue = Alert(ActivityTarget.Verification);
        overdue.Event = Notice.Overdue;
        db.AddRange(listing, missing, report, warning, reinstated, verification, moved, overdue);
        await db.SaveChangesAsync();

        ActivityDetailModel As(SharingProfile member) => new(new SharingProfiles(db),
            new VerificationWorkflow(db, TimeProvider.System), new Discovery(db, TimeProvider.System), db)
        {
            PageContext = new PageContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(new ClaimsIdentity([
                        new Claim("iss", issuer), new Claim("sub", member.Subject),
                        new Claim("member", "true"), new Claim("email_verified", "true")
                    ], "test"))
                }
            }
        };
        var model = As(owner);
        async Task<RedirectToPageResult> Navigate(ActivityEntry alert) =>
            Assert.IsType<RedirectToPageResult>(await model.OnGetAsync(alert.Id, default));
        Assert.Equal("/Listings/Details", (await Navigate(listing)).PageName);
        offer.Paused = true;
        await db.SaveChangesAsync();
        Assert.Equal("/Listings/Mine", (await Navigate(listing)).PageName);
        offer.ModerationStatus = ListingModerationStatus.SoftRemoved;
        await db.SaveChangesAsync();
        Assert.Equal("/Listings/Edit", (await Navigate(listing)).PageName);
        db.Add(new ModerationCase
        {
            SubjectId = offer.Id, SubjectKind = ReportSubjectKind.Listing, SubjectOwnerId = owner.Id,
            State = ModerationCaseState.PendingResubmissionReview
        });
        await db.SaveChangesAsync();
        Assert.Equal("/Listings/Removed", (await Navigate(listing)).PageName);
        offer.ModerationStatus = ListingModerationStatus.ModerationRemoved;
        await db.SaveChangesAsync();
        Assert.Equal("/Listings/Removed", (await Navigate(listing)).PageName);
        Assert.IsType<PageResult>(await model.OnGetAsync(missing.Id, default));
        Assert.Equal("Listing unavailable", model.Heading);
        Assert.IsType<PageResult>(await model.OnGetAsync(report.Id, default));
        Assert.Equal("Report outcome", model.Heading);
        Assert.Equal(report.Summary, model.Summary);
        Assert.IsType<PageResult>(await model.OnGetAsync(warning.Id, default));
        Assert.Equal("Formal warning", model.Heading);
        Assert.IsType<NotFoundResult>(await As(other).OnGetAsync(warning.Id, default));
        Assert.Equal("/Listings/Mine", (await Navigate(reinstated)).PageName);
        Assert.Equal($"case-{verification.CaseId}", (await Navigate(verification)).Fragment);
        Assert.Equal("Address", (await Navigate(moved)).Fragment);
        var anonymous = As(owner);
        anonymous.HttpContext.User = new ClaimsPrincipal();
        Assert.IsType<ForbidResult>(await anonymous.OnGetAsync(report.Id, default));
        Assert.False(await db.Set<ActivityEntry>().AnyAsync(a => a.OwnerId == owner.Id && a.Seen));

        using var host = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Development");
            builder.UseSetting("ConnectionStrings:MarketConnectDb", db.Database.GetConnectionString());
            builder.UseSetting("Identity:Authority", issuer);
            builder.UseSetting("Identity:ClientSecret", "activity-test");
            builder.ConfigureTestServices(services =>
            {
                services.AddSingleton(new ActivityIdentity(issuer));
                services.AddAuthentication(options => options.DefaultAuthenticateScheme = "ActivityTest")
                    .AddScheme<AuthenticationSchemeOptions, ActivityAuthentication>("ActivityTest", _ => { });
            });
        });
        using var client = host.CreateClient(new WebApplicationFactoryClientOptions
            { BaseAddress = new Uri("https://localhost"), AllowAutoRedirect = false });
        client.DefaultRequestHeaders.Add("X-Activity-Test-Subject", owner.Subject);
        var feed = await client.GetStringAsync("/Activity");
        Assert.Contains($"/ActivityDetail/{report.Id}", feed);
        Assert.Contains($"/Verification#case-{verification.CaseId}", feed);
        Assert.Contains("Re-verification required", feed);
        Assert.Contains("Waiting more than 48 hours", feed);
        var outcome = await client.GetStringAsync($"/ActivityDetail/{report.Id}");
        Assert.Contains("<h1>Report outcome</h1>", outcome);
        Assert.Contains("Your report was upheld and action was taken.", outcome);
        client.DefaultRequestHeaders.Remove("X-Activity-Test-Subject");
        client.DefaultRequestHeaders.Add("X-Activity-Test-Subject", other.Subject);
        Assert.Contains("No activity yet", await client.GetStringAsync("/Activity"));
        Assert.Equal(System.Net.HttpStatusCode.NotFound, (await client.GetAsync($"/ActivityDetail/{report.Id}")).StatusCode);
    }

    [Fact]
    public async Task UnseenActivityFilteredIndexCoversCountsAcknowledgementsAndExchangeMessages()
    {
        const int historicalSeenCount = 5000;
        var issuer = $"https://{Guid.NewGuid():N}.test";
        var exchangeId = Guid.NewGuid();
        SharingProfile owner;
        long unseenMessageId;
        string connectionString;

        await using (var setupDb = database.Open())
        {
            connectionString = setupDb.Database.GetConnectionString()!;
            owner = new SharingProfile { Issuer = issuer, Subject = $"member-{Guid.NewGuid():N}", ProfileName = "Active Member" };
            setupDb.Add(owner);
            await setupDb.SaveChangesAsync();

            var conn = (SqlConnection)setupDb.Database.GetDbConnection();
            await conn.OpenAsync();

            // Verify sys.indexes metadata for both the existing unfiltered index and the new filtered covering index.
            await using (var indexCmd = conn.CreateCommand())
            {
                indexCmd.CommandText = """
                    SELECT i.name, i.has_filter, i.filter_definition
                    FROM sys.indexes i
                    WHERE i.object_id = OBJECT_ID(N'dbo.ActivityEntry')
                      AND i.name IN (N'IX_ActivityEntry_OwnerId_Id', N'IX_ActivityEntry_OwnerId_Id_Unseen')
                    """;
                var indexes = new Dictionary<string, (bool HasFilter, string? Filter)>(StringComparer.Ordinal);
                await using var reader = await indexCmd.ExecuteReaderAsync();
                while (await reader.ReadAsync())
                {
                    indexes[reader.GetString(0)] = (reader.GetBoolean(1), reader.IsDBNull(2) ? null : reader.GetString(2));
                }

                Assert.True(indexes.ContainsKey("IX_ActivityEntry_OwnerId_Id"), "Existing unfiltered (OwnerId, Id) index must remain intact.");
                Assert.False(indexes["IX_ActivityEntry_OwnerId_Id"].HasFilter);

                Assert.True(indexes.ContainsKey("IX_ActivityEntry_OwnerId_Id_Unseen"), "Filtered covering index for unseen activity must exist.");
                Assert.True(indexes["IX_ActivityEntry_OwnerId_Id_Unseen"].HasFilter);
                Assert.Equal("([Seen]=(0))", indexes["IX_ActivityEntry_OwnerId_Id_Unseen"].Filter);
            }

            await using (var colCmd = conn.CreateCommand())
            {
                colCmd.CommandText = """
                    SELECT c.name, ic.is_included_column
                    FROM sys.indexes i
                    JOIN sys.index_columns ic ON ic.object_id = i.object_id AND ic.index_id = i.index_id
                    JOIN sys.columns c ON c.object_id = ic.object_id AND c.column_id = ic.column_id
                    WHERE i.object_id = OBJECT_ID(N'dbo.ActivityEntry')
                      AND i.name = N'IX_ActivityEntry_OwnerId_Id_Unseen'
                    ORDER BY ic.is_included_column, ic.key_ordinal, c.name
                    """;
                var keyCols = new List<string>();
                var includedCols = new List<string>();
                await using var reader = await colCmd.ExecuteReaderAsync();
                while (await reader.ReadAsync())
                {
                    if (reader.GetBoolean(1)) includedCols.Add(reader.GetString(0));
                    else keyCols.Add(reader.GetString(0));
                }

                Assert.Equal(["OwnerId", "Id"], keyCols);
                Assert.Equal(["Summary", "Target", "TargetId"], includedCols);
            }

            // Seed thousands of historical Seen = true rows for this member.
            await using (var seedCmd = conn.CreateCommand())
            {
                seedCmd.CommandText = """
                    ;WITH nums AS (
                        SELECT TOP (@count) ROW_NUMBER() OVER (ORDER BY (SELECT NULL)) AS n
                        FROM sys.all_objects a CROSS JOIN sys.all_objects b
                    )
                    INSERT INTO dbo.ActivityEntry (OwnerId, CaseId, Kind, Event, Target, TargetId, Summary, At, Seen)
                    SELECT @ownerId, NULL, 0, 0, 1, NULL, CONCAT(N'Historical alert ', n), SYSDATETIMEOFFSET(), CAST(1 AS bit)
                    FROM nums;
                    """;
                seedCmd.Parameters.AddWithValue("@count", historicalSeenCount);
                seedCmd.Parameters.AddWithValue("@ownerId", owner.Id);
                var inserted = await seedCmd.ExecuteNonQueryAsync();
                Assert.Equal(historicalSeenCount, inserted);
            }

            var unseenGeneral1 = new ActivityEntry
            {
                OwnerId = owner.Id, Target = ActivityTarget.ReportOutcome, TargetId = Guid.NewGuid(),
                Summary = "Your report was reviewed.", At = DateTimeOffset.UtcNow, Seen = false
            };
            var unseenGeneral2 = new ActivityEntry
            {
                OwnerId = owner.Id, Target = ActivityTarget.Warning, TargetId = Guid.NewGuid(),
                Summary = "Formal warning: please review guidelines.", At = DateTimeOffset.UtcNow, Seen = false
            };
            var unseenMessage = new ActivityEntry
            {
                OwnerId = owner.Id, Target = ActivityTarget.Exchange, TargetId = exchangeId,
                Summary = ExchangeWorkflow.MessageAlertPrefix + "Alice", At = DateTimeOffset.UtcNow, Seen = false
            };
            setupDb.AddRange(unseenGeneral1, unseenGeneral2, unseenMessage);
            await setupDb.SaveChangesAsync();
            unseenMessageId = unseenMessage.Id;

            await using (var statsCmd = conn.CreateCommand())
            {
                statsCmd.CommandText = "UPDATE STATISTICS dbo.ActivityEntry WITH FULLSCAN;";
                await statsCmd.ExecuteNonQueryAsync();
            }
        }

        // Capture EF Core's exact SQL and verify SHOWPLAN_XML + STATISTICS IO on unseen count and unseen message lookup.
        var recorder = new SqlCommandRecorder();
        var options = new DbContextOptionsBuilder<MarketConnectDbContext>()
            .UseSqlServer(connectionString)
            .AddInterceptors(recorder)
            .Options;

        await using (var db = new MarketConnectDbContext(options))
        {
            // 1) _ActivityLink.cshtml unseen count query
            recorder.LastCommand = null;
            var unseenCount = await db.Set<ActivityEntry>().CountAsync(x => !x.Seen &&
                db.Profiles.Any(p => p.Id == x.OwnerId && p.Subject == owner.Subject && p.Issuer == issuer));
            Assert.Equal(3, unseenCount);
            var linkSql = Assert.IsType<CapturedSql>(recorder.LastCommand);
            var linkReads = await MeasureLogicalReadsAsync(connectionString, linkSql, "ActivityEntry");
            Assert.InRange(linkReads, 1, 5);
            AssertUsesFilteredIndexWithoutKeyLookup(await GetShowplanXmlAsync(connectionString, linkSql));

            // 2) ExchangeWorkflow.UnseenMessageIdAsync query
            var exchangeWorkflow = new ExchangeWorkflow(db, TimeProvider.System);
            recorder.LastCommand = null;
            var foundMessageId = await exchangeWorkflow.UnseenMessageIdAsync(owner.Id, exchangeId, default);
            Assert.Equal(unseenMessageId, foundMessageId);
            var messageSql = Assert.IsType<CapturedSql>(recorder.LastCommand);
            var messageReads = await MeasureLogicalReadsAsync(connectionString, messageSql, "ActivityEntry");
            Assert.InRange(messageReads, 1, 5);
            AssertUsesFilteredIndexWithoutKeyLookup(await GetShowplanXmlAsync(connectionString, messageSql));
        }

        // Verify _ActivityLink.cshtml rendered count, ExchangeWorkflow.MarkMessageSeenAsync, and ActivityModel.OnPostAsync.
        using var host = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Development");
            builder.UseSetting("ConnectionStrings:MarketConnectDb", connectionString);
            builder.UseSetting("Identity:Authority", issuer);
            builder.UseSetting("Identity:ClientSecret", "activity-test");
            builder.ConfigureTestServices(services =>
            {
                services.AddSingleton(new ActivityIdentity(issuer));
                services.AddAuthentication(options => options.DefaultAuthenticateScheme = "ActivityTest")
                    .AddScheme<AuthenticationSchemeOptions, ActivityAuthentication>("ActivityTest", _ => { });
            });
        });
        using var client = host.CreateClient(new WebApplicationFactoryClientOptions
            { BaseAddress = new Uri("https://localhost"), AllowAutoRedirect = false });
        client.DefaultRequestHeaders.Add("X-Activity-Test-Subject", owner.Subject);

        var initialHtml = await client.GetStringAsync("/Activity");
        Assert.Contains("Activity (3)", initialHtml);

        // Mark the exchange message seen via ExchangeWorkflow and confirm unseen message & header count update.
        await using (var db = database.Open())
        {
            var exchangeWorkflow = new ExchangeWorkflow(db, TimeProvider.System);
            await exchangeWorkflow.MarkMessageSeenAsync(owner.Id, exchangeId, unseenMessageId, default);
            Assert.Null(await exchangeWorkflow.UnseenMessageIdAsync(owner.Id, exchangeId, default));
        }

        var afterMessageSeenHtml = await client.GetStringAsync("/Activity");
        Assert.Contains("Activity (2)", afterMessageSeenHtml);

        // Acknowledge remaining unseen alerts via ActivityModel.OnPostAsync and confirm recount is 0.
        await using (var db = database.Open())
        {
            var activityModel = new ActivityModel(
                new SharingProfiles(db),
                new VerificationWorkflow(db, TimeProvider.System),
                new RequestWorkflow(db, TimeProvider.System),
                new ExchangeWorkflow(db, TimeProvider.System),
                new EphemeralDataProtectionProvider())
            {
                PageContext = new PageContext
                {
                    HttpContext = new DefaultHttpContext
                    {
                        User = new ClaimsPrincipal(new ClaimsIdentity([
                            new Claim("iss", issuer), new Claim("sub", owner.Subject),
                            new Claim("member", "true"), new Claim("email_verified", "true")
                        ], "test"))
                    }
                }
            };

            Assert.IsType<PageResult>(await activityModel.OnGetAsync(null, default));
            Assert.NotEmpty(activityModel.Receipt);
            var ackResult = Assert.IsType<JsonResult>(await activityModel.OnPostAsync(activityModel.Receipt, default));
            Assert.Equal(0, ackResult.Value);

            Assert.Equal(historicalSeenCount + 3, await db.Set<ActivityEntry>().CountAsync(a => a.OwnerId == owner.Id));
            Assert.Equal(0, await db.Set<ActivityEntry>().CountAsync(a => a.OwnerId == owner.Id && !a.Seen));
        }

        var afterAckHtml = await client.GetStringAsync("/Activity");
        Assert.Contains("Activity (0)", afterAckHtml);
    }

    private static async Task ExecuteNonQueryAsync(SqlConnection conn, string sql)
    {
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = sql;
        await cmd.ExecuteNonQueryAsync();
    }

    private static async Task<int> MeasureLogicalReadsAsync(string connectionString, CapturedSql captured, string tableName)
    {
        await using var ioConn = new SqlConnection(connectionString);
        await ioConn.OpenAsync();
        var messages = new List<string>();
        ioConn.InfoMessage += (_, e) => messages.Add(e.Message);

        await ExecuteNonQueryAsync(ioConn, "SET STATISTICS IO ON;");
        try
        {
            await using var cmd = ioConn.CreateCommand();
            cmd.CommandText = captured.CommandText;
            foreach (var p in captured.Parameters)
            {
                cmd.Parameters.Add(((ICloneable)p).Clone());
            }

            await using var reader = await cmd.ExecuteReaderAsync();
            do
            {
                while (await reader.ReadAsync()) { }
            } while (await reader.NextResultAsync());
        }
        finally
        {
            await ExecuteNonQueryAsync(ioConn, "SET STATISTICS IO OFF;");
        }

        return ParseLogicalReads(messages, tableName);
    }

    private static int ParseLogicalReads(IEnumerable<string> messages, string tableName)
    {
        var pattern = new Regex($@"Table '{Regex.Escape(tableName)}'\. Scan count \d+, logical reads (\d+)", RegexOptions.CultureInvariant);
        var total = 0;
        var matched = false;
        foreach (var message in messages)
        {
            foreach (Match match in pattern.Matches(message))
            {
                matched = true;
                total += int.Parse(match.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);
            }
        }

        Assert.True(matched, $"Expected STATISTICS IO output for table '{tableName}', got: {string.Join(" | ", messages)}");
        return total;
    }

    private static async Task<string> GetShowplanXmlAsync(string connectionString, CapturedSql captured)
    {
        await using var planConn = new SqlConnection(connectionString);
        await planConn.OpenAsync();
        await ExecuteNonQueryAsync(planConn, "SET SHOWPLAN_XML ON;");
        try
        {
            await using var cmd = planConn.CreateCommand();
            var declarations = string.Join(Environment.NewLine, captured.Parameters.Select(FormatDeclaration));
            cmd.CommandText = string.IsNullOrEmpty(declarations)
                ? captured.CommandText
                : declarations + Environment.NewLine + captured.CommandText;

            var xml = await cmd.ExecuteScalarAsync();
            return Assert.IsType<string>(xml);
        }
        finally
        {
            await ExecuteNonQueryAsync(planConn, "SET SHOWPLAN_XML OFF;");
        }
    }

    private static string FormatDeclaration(SqlParameter p)
    {
        var name = p.ParameterName.StartsWith('@') ? p.ParameterName : "@" + p.ParameterName;
        return p.Value switch
        {
            Guid g => $"DECLARE {name} uniqueidentifier = '{g:D}';",
            string s => $"DECLARE {name} nvarchar({(p.Size > 0 ? p.Size.ToString(System.Globalization.CultureInfo.InvariantCulture) : "max")}) = N'{s.Replace("'", "''")}';",
            int i => $"DECLARE {name} int = {i.ToString(System.Globalization.CultureInfo.InvariantCulture)};",
            long l => $"DECLARE {name} bigint = {l.ToString(System.Globalization.CultureInfo.InvariantCulture)};",
            bool b => $"DECLARE {name} bit = {(b ? 1 : 0)};",
            _ => throw new NotSupportedException($"Unsupported parameter type for SHOWPLAN_XML: {p.Value?.GetType().Name ?? "null"}")
        };
    }

    private static void AssertUsesFilteredIndexWithoutKeyLookup(string showplanXml)
    {
        XNamespace ns = "http://schemas.microsoft.com/sqlserver/2004/07/showplan";
        var doc = XDocument.Parse(showplanXml);
        var activityObjects = doc.Descendants(ns + "Object")
            .Where(o => string.Equals((string?)o.Attribute("Table"), "[ActivityEntry]", StringComparison.OrdinalIgnoreCase))
            .ToList();

        Assert.NotEmpty(activityObjects);
        Assert.Contains(activityObjects, o =>
            string.Equals((string?)o.Attribute("Index"), "[IX_ActivityEntry_OwnerId_Id_Unseen]", StringComparison.OrdinalIgnoreCase));

        var keyLookups = doc.Descendants(ns + "IndexScan")
            .Where(s =>
                ((string?)s.Attribute("Lookup") is "1" or "true") &&
                s.Elements(ns + "Object").Any(o =>
                    string.Equals((string?)o.Attribute("Table"), "[ActivityEntry]", StringComparison.OrdinalIgnoreCase)))
            .ToList();

        Assert.Empty(keyLookups);
    }

    private sealed record CapturedSql(string CommandText, IReadOnlyList<SqlParameter> Parameters);

    private sealed class SqlCommandRecorder : DbCommandInterceptor
    {
        public CapturedSql? LastCommand { get; set; }

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result,
            CancellationToken cancellationToken = default)
        {
            Capture(command);
            return base.ReaderExecutingAsync(command, eventData, result, cancellationToken);
        }

        public override ValueTask<InterceptionResult<object>> ScalarExecutingAsync(
            DbCommand command, CommandEventData eventData, InterceptionResult<object> result,
            CancellationToken cancellationToken = default)
        {
            Capture(command);
            return base.ScalarExecutingAsync(command, eventData, result, cancellationToken);
        }

        private void Capture(DbCommand command)
        {
            var parameters = command.Parameters.Cast<SqlParameter>()
                .Select(p => (SqlParameter)((ICloneable)p).Clone())
                .ToList();
            LastCommand = new CapturedSql(command.CommandText, parameters);
        }
    }

    private sealed record ActivityIdentity(string Issuer);

    private sealed class ActivityAuthentication(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger,
        UrlEncoder encoder, ActivityIdentity identity) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            var principal = new ClaimsPrincipal(new ClaimsIdentity([
                new Claim("iss", identity.Issuer), new Claim("sub", Request.Headers["X-Activity-Test-Subject"].ToString()),
                new Claim("member", "true"), new Claim("email_verified", "true")
            ], Scheme.Name));
            return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(principal, Scheme.Name)));
        }
    }
}
