using System.Diagnostics;
using System.Net;
using AngleSharp;
using AngleSharp.Dom;
using Duende.IdentityServer.EntityFramework.DbContexts;
using Duende.IdentityServer.EntityFramework.Options;
using Duende.IdentityServer.Models;
using Duende.IdentityServer.Services;
using MarketConnect.Admin.Data;
using MarketConnect.Admin.Data.Adapters;
using MarketConnect.Admin.Services.Diagnostics;
using MarketConnect.Admin.Services.Users;
using MarketConnect.Admin.Tests.Infrastructure;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Moq;

namespace MarketConnect.Admin.Tests.Diagnostics;

public class DiagnosticsConcurrencyAndSummaryTests : IDisposable
{
    private readonly List<IDisposable> _disposables = new();

    public void Dispose()
    {
        foreach (IDisposable disposable in _disposables) disposable.Dispose();
    }

    [Fact]
    public async Task GetSummaryAsync_SkipsValidationKeysAndClaimHolderMaterialization()
    {
        using ConfigurationDbContext configDb = CreateConfigDb();
        using PersistedGrantDbContext grantDb = CreateGrantDb();

        var identityStore = new Mock<IIdentityDiagnosticsStore>(MockBehavior.Strict);
        identityStore.Setup(s => s.CanConnectAsync(It.IsAny<CancellationToken>())).ReturnsAsync(true);
        identityStore.Setup(s => s.GetDistinctUserClaimTypesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(["role", "dept"]);
        identityStore.Setup(s => s.CountClaimHoldersAsync(
                It.Is<IReadOnlyCollection<string>>(types => types.SequenceEqual(new[] { "role" })),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(4);

        var keyMaterial = new Mock<IKeyMaterialService>(MockBehavior.Strict);
        keyMaterial.Setup(k => k.GetSigningCredentialsAsync(null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(CreateSigningCredentials("summary-key-1"));

        var service = new DiagnosticsService(
            identityStore.Object,
            configDb,
            grantDb,
            keyMaterial.Object,
            CreateReservedPolicy(),
            NullLogger<DiagnosticsService>.Instance);

        DiagnosticsSummaryModel summary = await service.GetSummaryAsync();

        Assert.Equal("summary-key-1", summary.SigningKeyId);
        Assert.Equal(4, summary.ReservedClaimHolderCount);
        Assert.Equal(3, summary.StoreHealth.Count);
        Assert.All(summary.StoreHealth, s => Assert.True(s.IsHealthy));

        identityStore.Verify(
            s => s.GetClaimHoldersAsync(It.IsAny<IReadOnlyCollection<string>>(), It.IsAny<CancellationToken>()),
            Times.Never);
        keyMaterial.Verify(
            k => k.GetValidationKeysAsync(It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task GetSummaryAsync_RunsIndependentBranchesConcurrently_AndKeepsIdentityQueriesSequential()
    {
        // All 4 branches must arrive at the barrier concurrently; sequential execution will time out and fail.
        var barrier = new AsyncBarrier(4);
        var identityOrder = new List<string>();

        using ConfigurationDbContext configDb = CreateConfigDb(async ct =>
        {
            await barrier.SignalAndWaitAsync(ct);
            return true;
        });
        using PersistedGrantDbContext grantDb = CreateGrantDb(async ct =>
        {
            await barrier.SignalAndWaitAsync(ct);
            return true;
        });

        var identityStore = new Mock<IIdentityDiagnosticsStore>(MockBehavior.Strict);
        identityStore.Setup(s => s.CanConnectAsync(It.IsAny<CancellationToken>()))
            .Returns(async (CancellationToken ct) =>
            {
                identityOrder.Add("CanConnect:start");
                await barrier.SignalAndWaitAsync(ct);
                identityOrder.Add("CanConnect:end");
                return true;
            });
        identityStore.Setup(s => s.GetDistinctUserClaimTypesAsync(It.IsAny<CancellationToken>()))
            .Returns(() =>
            {
                identityOrder.Add("GetDistinct");
                return Task.FromResult<IReadOnlyList<string>>(["role"]);
            });
        identityStore.Setup(s => s.CountClaimHoldersAsync(
                It.IsAny<IReadOnlyCollection<string>>(),
                It.IsAny<CancellationToken>()))
            .Returns(() =>
            {
                identityOrder.Add("CountClaimHolders");
                return Task.FromResult(2);
            });

        var keyMaterial = new Mock<IKeyMaterialService>(MockBehavior.Strict);
        keyMaterial.Setup(k => k.GetSigningCredentialsAsync(null, It.IsAny<CancellationToken>()))
            .Returns(async (IEnumerable<string>? _, CancellationToken ct) =>
            {
                await barrier.SignalAndWaitAsync(ct);
                return CreateSigningCredentials("parallel-key");
            });

        var service = new DiagnosticsService(
            identityStore.Object,
            configDb,
            grantDb,
            keyMaterial.Object,
            CreateReservedPolicy(),
            NullLogger<DiagnosticsService>.Instance);

        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        DiagnosticsSummaryModel summary = await service.GetSummaryAsync(cts.Token);

        Assert.Equal("parallel-key", summary.SigningKeyId);
        Assert.Equal(2, summary.ReservedClaimHolderCount);
        Assert.Equal(
            ["CanConnect:start", "CanConnect:end", "GetDistinct", "CountClaimHolders"],
            identityOrder);
    }

    [Fact]
    public async Task GetDiagnosticsAsync_RunsIndependentBranchesConcurrently_AndKeepsPerContextAndKeyCallsSequential()
    {
        var barrier = new AsyncBarrier(4);
        var identityOrder = new List<string>();
        var keyOrder = new List<string>();

        using ConfigurationDbContext configDb = CreateConfigDb(async ct =>
        {
            await barrier.SignalAndWaitAsync(ct);
            return true;
        });
        using PersistedGrantDbContext grantDb = CreateGrantDb(async ct =>
        {
            await barrier.SignalAndWaitAsync(ct);
            return true;
        });

        var identityStore = new Mock<IIdentityDiagnosticsStore>(MockBehavior.Strict);
        identityStore.Setup(s => s.CanConnectAsync(It.IsAny<CancellationToken>()))
            .Returns(async (CancellationToken ct) =>
            {
                identityOrder.Add("CanConnect:start");
                await barrier.SignalAndWaitAsync(ct);
                identityOrder.Add("CanConnect:end");
                return true;
            });
        identityStore.Setup(s => s.GetDistinctUserClaimTypesAsync(It.IsAny<CancellationToken>()))
            .Returns(() =>
            {
                identityOrder.Add("GetDistinct");
                return Task.FromResult<IReadOnlyList<string>>(["role"]);
            });
        identityStore.Setup(s => s.GetClaimHoldersAsync(
                It.IsAny<IReadOnlyCollection<string>>(),
                It.IsAny<CancellationToken>()))
            .Returns(() =>
            {
                identityOrder.Add("GetClaimHolders");
                return Task.FromResult<IReadOnlyList<ReservedClaimHolder>>([]);
            });

        SigningCredentials creds = CreateSigningCredentials("full-parallel-key");
        var keyMaterial = new Mock<IKeyMaterialService>(MockBehavior.Strict);
        keyMaterial.Setup(k => k.GetSigningCredentialsAsync(null, It.IsAny<CancellationToken>()))
            .Returns(async (IEnumerable<string>? _, CancellationToken ct) =>
            {
                keyOrder.Add("GetSigningCredentials:start");
                await barrier.SignalAndWaitAsync(ct);
                keyOrder.Add("GetSigningCredentials:end");
                return creds;
            });
        keyMaterial.Setup(k => k.GetValidationKeysAsync(It.IsAny<CancellationToken>()))
            .Returns(() =>
            {
                keyOrder.Add("GetValidationKeys");
                return Task.FromResult<IReadOnlyCollection<SecurityKeyInfo>>(
                    [new SecurityKeyInfo { Key = creds.Key, SigningAlgorithm = creds.Algorithm }]);
            });

        var service = new DiagnosticsService(
            identityStore.Object,
            configDb,
            grantDb,
            keyMaterial.Object,
            CreateReservedPolicy(),
            NullLogger<DiagnosticsService>.Instance);

        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        DiagnosticsModel result = await service.GetDiagnosticsAsync(cts.Token);

        Assert.Equal("full-parallel-key", result.SigningKeyId);
        Assert.Single(result.ActiveValidationKeys);
        Assert.Equal(
            ["CanConnect:start", "CanConnect:end", "GetDistinct", "GetClaimHolders"],
            identityOrder);
        Assert.Equal(
            ["GetSigningCredentials:start", "GetSigningCredentials:end", "GetValidationKeys"],
            keyOrder);
    }

    [Fact]
    public async Task GetSummaryAsync_WithSimulatedStoreLatencyAndSeededClaims_CutsLatencyAndAvoidsRowMaterialization()
    {
        TimeSpan simulatedLatency = TimeSpan.FromMilliseconds(120);

        // Seed real SQLite ApplicationDbContext with 500 ordinary claims and 5 reserved claims.
        string dbPath = Path.Combine(Path.GetTempPath(), $"mc-diag-bench-{Guid.NewGuid():N}.db");
        try
        {
            DbContextOptions<ApplicationDbContext> appOptions = new DbContextOptionsBuilder<ApplicationDbContext>()
                .UseSqlite($"DataSource={dbPath}")
                .Options;

            await using (var seedDb = new ApplicationDbContext(appOptions))
            {
                await seedDb.Database.EnsureCreatedAsync();

                var user = new ApplicationUser
                {
                    Id = "seed-user-1",
                    UserName = "bench-user",
                    NormalizedUserName = "BENCH-USER",
                    Email = "bench@sales.local",
                    NormalizedEmail = "BENCH@SALES.LOCAL",
                    FullName = "Bench User"
                };
                seedDb.Users.Add(user);

                for (int i = 0; i < 500; i++)
                {
                    seedDb.UserClaims.Add(new IdentityUserClaim<string>
                    {
                        UserId = user.Id,
                        ClaimType = $"custom_claim_{i % 25}",
                        ClaimValue = $"val-{i}"
                    });
                }

                for (int i = 0; i < 5; i++)
                {
                    seedDb.UserClaims.Add(new IdentityUserClaim<string>
                    {
                        UserId = user.Id,
                        ClaimType = "role",
                        ClaimValue = $"Elevated-{i}"
                    });
                }

                await seedDb.SaveChangesAsync();
            }

            await using var appDb = new ApplicationDbContext(appOptions);
            var efStore = new EfIdentityDiagnosticsStore(appDb);
            var countingIdentityStore = new InstrumentedIdentityStore(efStore, simulatedLatency);

            using ConfigurationDbContext configDb = CreateConfigDb(async ct =>
            {
                await Task.Delay(simulatedLatency, ct);
                return true;
            });
            using PersistedGrantDbContext grantDb = CreateGrantDb(async ct =>
            {
                await Task.Delay(simulatedLatency, ct);
                return true;
            });

            int validationKeyCalls = 0;
            SigningCredentials creds = CreateSigningCredentials("bench-key-1");
            var keyMaterial = new Mock<IKeyMaterialService>();
            keyMaterial.Setup(k => k.GetSigningCredentialsAsync(null, It.IsAny<CancellationToken>()))
                .Returns(async (IEnumerable<string>? _, CancellationToken ct) =>
                {
                    await Task.Delay(simulatedLatency, ct);
                    return creds;
                });
            keyMaterial.Setup(k => k.GetValidationKeysAsync(It.IsAny<CancellationToken>()))
                .Returns(async (CancellationToken ct) =>
                {
                    Interlocked.Increment(ref validationKeyCalls);
                    await Task.Delay(simulatedLatency, ct);
                    return (IReadOnlyCollection<SecurityKeyInfo>)
                        [new SecurityKeyInfo { Key = creds.Key, SigningAlgorithm = creds.Algorithm }];
                });

            var service = new DiagnosticsService(
                countingIdentityStore,
                configDb,
                grantDb,
                keyMaterial.Object,
                CreateReservedPolicy(),
                NullLogger<DiagnosticsService>.Instance);

            var sw = Stopwatch.StartNew();
            DiagnosticsSummaryModel summary = await service.GetSummaryAsync();
            sw.Stop();

            // 4 branches * 120ms = 480ms if sequential; parallel execution should complete near ~120ms.
            Assert.True(
                sw.Elapsed < TimeSpan.FromMilliseconds(360),
                $"Expected parallel GetSummaryAsync (<360ms vs 480ms sequential), actual: {sw.ElapsedMilliseconds}ms");
            Assert.Equal(5, summary.ReservedClaimHolderCount);
            Assert.Equal("bench-key-1", summary.SigningKeyId);
            Assert.Equal(0, countingIdentityStore.GetClaimHoldersCallCount);
            Assert.Equal(1, countingIdentityStore.CountClaimHoldersCallCount);
            Assert.Equal(0, validationKeyCalls);
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            if (File.Exists(dbPath)) File.Delete(dbPath);
        }
    }

    [Fact]
    public async Task GetSummaryAsync_And_GetDiagnosticsAsync_PreserveErrorFallbacks()
    {
        using ConfigurationDbContext configDb = CreateConfigDb(_ =>
            throw new InvalidOperationException("Simulated connection failure"));
        using PersistedGrantDbContext grantDb = CreateGrantDb();

        var identityStore = new Mock<IIdentityDiagnosticsStore>();
        identityStore.Setup(s => s.CanConnectAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("identity down"));
        identityStore.Setup(s => s.GetDistinctUserClaimTypesAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("claims query failed"));

        var keyMaterial = new Mock<IKeyMaterialService>();
        keyMaterial.Setup(k => k.GetSigningCredentialsAsync(null, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("signing key failed"));
        keyMaterial.Setup(k => k.GetValidationKeysAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("validation keys failed"));

        var service = new DiagnosticsService(
            identityStore.Object,
            configDb,
            grantDb,
            keyMaterial.Object,
            CreateReservedPolicy(),
            NullLogger<DiagnosticsService>.Instance);

        DiagnosticsSummaryModel summary = await service.GetSummaryAsync();
        Assert.False(summary.StoreHealth[0].IsHealthy);
        Assert.Equal("An error occurred while checking store health.", summary.StoreHealth[0].Detail);
        Assert.False(summary.StoreHealth[1].IsHealthy);
        Assert.True(summary.StoreHealth[2].IsHealthy);
        Assert.Equal("(error)", summary.SigningKeyId);
        Assert.Equal(0, summary.ReservedClaimHolderCount);

        DiagnosticsModel full = await service.GetDiagnosticsAsync();
        Assert.False(full.StoreHealth[0].IsHealthy);
        Assert.False(full.StoreHealth[1].IsHealthy);
        Assert.True(full.StoreHealth[2].IsHealthy);
        Assert.Equal("(error)", full.SigningKeyId);
        Assert.Equal("(error)", full.SigningAlgorithm);
        Assert.Empty(full.ActiveValidationKeys);
        Assert.Empty(full.ReservedClaimHolders);
    }

    [Fact]
    public async Task AdminDashboard_Get_CallsSummaryNotFullDiagnostics_AndRendersAlertAndBadge()
    {
        var mockService = new Mock<IDiagnosticsService>(MockBehavior.Strict);
        mockService.Setup(s => s.GetSummaryAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new DiagnosticsSummaryModel
            {
                StoreHealth =
                [
                    new StoreHealthStatus { Name = "Identity Store", IsHealthy = true, Detail = "Connected" },
                    new StoreHealthStatus
                    {
                        Name = "Configuration Store",
                        IsHealthy = false,
                        Detail = "Unable to connect to the store."
                    },
                    new StoreHealthStatus { Name = "Operational Store", IsHealthy = true, Detail = "Connected" }
                ],
                SigningKeyId = "active-key",
                ReservedClaimHolderCount = 2
            });

        var baseFactory = new AdminWebFactory();
        _disposables.Add(baseFactory);

        WebApplicationFactory<Program> factory = baseFactory.WithWebHostBuilder(builder =>
        {
            builder.ConfigureTestServices(services => { services.AddSingleton(mockService.Object); });
        });
        _disposables.Add(factory);

        HttpClient client = factory.CreateClient();
        HttpResponseMessage response = await client.GetAsync("/Admin");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        string html = await response.Content.ReadAsStringAsync();
        IBrowsingContext browsingContext = BrowsingContext.New(AngleSharp.Configuration.Default);
        IDocument document = await browsingContext.OpenAsync(req => req.Content(html));

        IElement? alert = document.QuerySelector("#dashboard-alert");
        Assert.NotNull(alert);
        Assert.Contains("Configuration Store store is degraded: Unable to connect to the store.", alert!.TextContent);
        Assert.Contains("2 users holding unauthorized reserved claim types.", alert.TextContent);

        IElement? badge = document.QuerySelector("#dashboard-card-diagnostics .card-badge");
        Assert.NotNull(badge);
        Assert.Equal("2", badge!.TextContent.Trim());

        mockService.Verify(s => s.GetSummaryAsync(It.IsAny<CancellationToken>()), Times.Once);
        mockService.Verify(s => s.GetDiagnosticsAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    private static ConfigurationDbContext CreateConfigDb(Func<CancellationToken, Task<bool>>? canConnect = null)
    {
        DbContextOptions<ConfigurationDbContext> options = new DbContextOptionsBuilder<ConfigurationDbContext>()
            .UseSqlite("DataSource=:memory:")
            .Options;

        return new InterceptedConfigurationDbContext(options, canConnect ?? (_ => Task.FromResult(true)));
    }

    private static PersistedGrantDbContext CreateGrantDb(Func<CancellationToken, Task<bool>>? canConnect = null)
    {
        DbContextOptions<PersistedGrantDbContext> options = new DbContextOptionsBuilder<PersistedGrantDbContext>()
            .UseSqlite("DataSource=:memory:")
            .Options;

        return new InterceptedPersistedGrantDbContext(options, canConnect ?? (_ => Task.FromResult(true)));
    }

    private static ReservedClaimTypePolicy CreateReservedPolicy()
    {
        var options = new IdentityOptions();
        options.ClaimsIdentity.RoleClaimType = "role";
        return new ReservedClaimTypePolicy(Options.Create(options));
    }

    private static SigningCredentials CreateSigningCredentials(string keyId)
    {
        var key = new SymmetricSecurityKey(new byte[32]) { KeyId = keyId };
        return new SigningCredentials(key, SecurityAlgorithms.HmacSha256);
    }

    private sealed class AsyncBarrier(int participantCount)
    {
        private int _remaining = participantCount;
        private readonly TaskCompletionSource _released = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task SignalAndWaitAsync(CancellationToken cancellationToken)
        {
            if (Interlocked.Decrement(ref _remaining) == 0)
                _released.TrySetResult();

            return _released.Task.WaitAsync(cancellationToken);
        }
    }

    private sealed class FakeDatabaseFacade(DbContext context, Func<CancellationToken, Task<bool>> canConnect)
        : DatabaseFacade(context)
    {
        public override Task<bool> CanConnectAsync(CancellationToken cancellationToken = default) =>
            canConnect(cancellationToken);
    }

    private sealed class InterceptedConfigurationDbContext : ConfigurationDbContext
    {
        private readonly DatabaseFacade _database;

        public InterceptedConfigurationDbContext(
            DbContextOptions<ConfigurationDbContext> options,
            Func<CancellationToken, Task<bool>> canConnect) : base(options)
        {
            StoreOptions = new ConfigurationStoreOptions();
            _database = new FakeDatabaseFacade(this, canConnect);
        }

        public override DatabaseFacade Database => _database;
    }

    private sealed class InterceptedPersistedGrantDbContext : PersistedGrantDbContext
    {
        private readonly DatabaseFacade _database;

        public InterceptedPersistedGrantDbContext(
            DbContextOptions<PersistedGrantDbContext> options,
            Func<CancellationToken, Task<bool>> canConnect) : base(options)
        {
            StoreOptions = new OperationalStoreOptions();
            _database = new FakeDatabaseFacade(this, canConnect);
        }

        public override DatabaseFacade Database => _database;
    }

    private sealed class InstrumentedIdentityStore(
        IIdentityDiagnosticsStore inner,
        TimeSpan connectDelay) : IIdentityDiagnosticsStore
    {
        private int _getClaimHoldersCalls;
        private int _countClaimHoldersCalls;

        public int GetClaimHoldersCallCount => Volatile.Read(ref _getClaimHoldersCalls);
        public int CountClaimHoldersCallCount => Volatile.Read(ref _countClaimHoldersCalls);

        public async Task<bool> CanConnectAsync(CancellationToken cancellationToken = default)
        {
            await Task.Delay(connectDelay, cancellationToken);
            return await inner.CanConnectAsync(cancellationToken);
        }

        public Task<IReadOnlyList<string>> GetDistinctUserClaimTypesAsync(
            CancellationToken cancellationToken = default) =>
            inner.GetDistinctUserClaimTypesAsync(cancellationToken);

        public Task<IReadOnlyList<ReservedClaimHolder>> GetClaimHoldersAsync(
            IReadOnlyCollection<string> claimTypes,
            CancellationToken cancellationToken = default)
        {
            Interlocked.Increment(ref _getClaimHoldersCalls);
            return inner.GetClaimHoldersAsync(claimTypes, cancellationToken);
        }

        public Task<int> CountClaimHoldersAsync(
            IReadOnlyCollection<string> claimTypes,
            CancellationToken cancellationToken = default)
        {
            Interlocked.Increment(ref _countClaimHoldersCalls);
            return inner.CountClaimHoldersAsync(claimTypes, cancellationToken);
        }
    }
}
