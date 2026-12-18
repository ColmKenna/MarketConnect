using MarketConnect.Admin.Services.AuditLogs;
using Moq;

namespace MarketConnect.Admin.Tests.AuditLogs;

public class AuditWriterExtensionsTests
{
    private readonly Mock<IAuditWriter> _auditWriterMock = new();

    [Fact]
    public async Task AuditDeniedAsync_WritesDeniedEventWithNullableTargetsAndForwardsCancellationToken()
    {
        using var cts = new CancellationTokenSource();
        AdminAuditEvent? captured = null;
        _auditWriterMock
            .Setup(w => w.WriteAsync(It.IsAny<AdminAuditEvent>(), cts.Token))
            .Callback<AdminAuditEvent, CancellationToken>((e, _) => captured = e)
            .Returns(Task.CompletedTask);

        await _auditWriterMock.Object.AuditDeniedAsync(
            AuditCategory.Role,
            AuditAction.Create,
            AuditReasonCode.NameCollision,
            null,
            "SysAdmin",
            "A role with that name already exists.",
            cts.Token);

        Assert.NotNull(captured);
        Assert.Equal(AuditCategory.Role, captured.Category);
        Assert.Equal(AuditAction.Create, captured.Action);
        Assert.Equal(AuditOutcome.Denied, captured.Outcome);
        Assert.Equal(AuditReasonCode.NameCollision, captured.ReasonCode);
        Assert.Null(captured.TargetId);
        Assert.Equal("SysAdmin", captured.TargetName);
        Assert.Equal("A role with that name already exists.", captured.Details);
        _auditWriterMock.Verify(w => w.WriteAsync(It.IsAny<AdminAuditEvent>(), cts.Token), Times.Once);
    }

    [Fact]
    public async Task AuditFailedAsync_WritesFailedEventAndMarksExceptionWithDeterministicCategoryKey()
    {
        var exception = new InvalidOperationException("Database unavailable");
        AdminAuditEvent? captured = null;
        _auditWriterMock
            .Setup(w => w.WriteAsync(It.IsAny<AdminAuditEvent>(), It.IsAny<CancellationToken>()))
            .Callback<AdminAuditEvent, CancellationToken>((e, _) => captured = e)
            .Returns(Task.CompletedTask);

        await _auditWriterMock.Object.AuditFailedAsync(
            AuditCategory.Client,
            AuditAction.UpdateBasics,
            "client-1",
            "Billing Portal",
            exception,
            CancellationToken.None);

        Assert.NotNull(captured);
        Assert.Equal(AuditCategory.Client, captured.Category);
        Assert.Equal(AuditAction.UpdateBasics, captured.Action);
        Assert.Equal(AuditOutcome.Failed, captured.Outcome);
        Assert.Equal(AuditReasonCode.PersistenceFailure, captured.ReasonCode);
        Assert.Equal("client-1", captured.TargetId);
        Assert.Equal("Billing Portal", captured.TargetName);
        Assert.Equal("Unexpected error (InvalidOperationException)", captured.Details);
        Assert.True(exception.Data.Contains("MarketConnect.Admin.Audit.Client.Failed"));
        Assert.Equal(true, exception.Data["MarketConnect.Admin.Audit.Client.Failed"]);
    }

    [Fact]
    public async Task AuditFailedAsync_SkipsDuplicateWriteForSameExceptionAndCategory()
    {
        var exception = new InvalidOperationException("Boom");

        await _auditWriterMock.Object.AuditFailedAsync(
            AuditCategory.User,
            AuditAction.DeleteUser,
            "user-1",
            "alice@example.com",
            exception,
            CancellationToken.None);

        await _auditWriterMock.Object.AuditFailedAsync(
            AuditCategory.User,
            AuditAction.DeleteUser,
            "user-1",
            "user-1",
            exception,
            CancellationToken.None);

        _auditWriterMock.Verify(w => w.WriteAsync(
            It.Is<AdminAuditEvent>(e => e.TargetName == "alice@example.com"),
            It.IsAny<CancellationToken>()), Times.Once);
        _auditWriterMock.Verify(w => w.WriteAsync(
            It.IsAny<AdminAuditEvent>(),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task AuditFailedAsync_RespectsExplicitFailureMarkerKeyOverride()
    {
        const string customMarker = "MarketConnect.Admin.Audit.ClientCreate.Failed";
        var exception = new InvalidOperationException("Insert failed");

        await _auditWriterMock.Object.AuditFailedAsync(
            AuditCategory.Client,
            AuditAction.Create,
            "client-1",
            "Named Client",
            exception,
            CancellationToken.None,
            customMarker);

        await _auditWriterMock.Object.AuditFailedAsync(
            AuditCategory.Client,
            AuditAction.Create,
            "client-1",
            "client-1",
            exception,
            CancellationToken.None,
            customMarker);

        Assert.True(exception.Data.Contains(customMarker));
        Assert.False(exception.Data.Contains("MarketConnect.Admin.Audit.Client.Failed"));
        _auditWriterMock.Verify(w => w.WriteAsync(
            It.Is<AdminAuditEvent>(e => e.TargetName == "Named Client"),
            It.IsAny<CancellationToken>()), Times.Once);
        _auditWriterMock.Verify(w => w.WriteAsync(
            It.IsAny<AdminAuditEvent>(),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task ExecuteAuditedAsync_WhenOperationSucceeds_ReturnsResultWithoutWritingAuditEvent()
    {
        string result = await _auditWriterMock.Object.ExecuteAuditedAsync(
            AuditCategory.ApiScope,
            AuditAction.Update,
            "orders.read",
            "Orders Read",
            () => Task.FromResult("ok"),
            CancellationToken.None);

        Assert.Equal("ok", result);
        _auditWriterMock.Verify(w => w.WriteAsync(
            It.IsAny<AdminAuditEvent>(),
            It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task ExecuteAuditedAsync_WhenOperationThrowsBeforeInnerCatch_AuditsFailureAndRethrowsOriginalException()
    {
        var expected = new TimeoutException("Connection timed out");

        TimeoutException thrown = await Assert.ThrowsAsync<TimeoutException>(() =>
            _auditWriterMock.Object.ExecuteAuditedAsync<string>(
                AuditCategory.Grant,
                AuditAction.Revoke,
                "grant-key-1",
                "grant-key-1",
                () => Task.FromException<string>(expected),
                CancellationToken.None));

        Assert.Same(expected, thrown);
        _auditWriterMock.Verify(w => w.WriteAsync(
            It.Is<AdminAuditEvent>(e =>
                e.Category == AuditCategory.Grant &&
                e.Action == AuditAction.Revoke &&
                e.Outcome == AuditOutcome.Failed &&
                e.ReasonCode == AuditReasonCode.PersistenceFailure &&
                e.TargetId == "grant-key-1" &&
                e.TargetName == "grant-key-1" &&
                e.Details == "Unexpected error (TimeoutException)"),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task ExecuteAuditedAsync_WhenInnerCatchAuditsNamedTarget_OuterWrapperSkipsDuplicateAudit()
    {
        var expected = new InvalidOperationException("SaveChanges failed");
        var writtenEvents = new List<AdminAuditEvent>();
        _auditWriterMock
            .Setup(w => w.WriteAsync(It.IsAny<AdminAuditEvent>(), It.IsAny<CancellationToken>()))
            .Callback<AdminAuditEvent, CancellationToken>((e, _) => writtenEvents.Add(e))
            .Returns(Task.CompletedTask);

        InvalidOperationException thrown = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _auditWriterMock.Object.ExecuteAuditedAsync<bool>(
                AuditCategory.Client,
                AuditAction.SetEnabled,
                "client-123",
                "client-123",
                async () =>
                {
                    try
                    {
                        throw expected;
                    }
                    catch (Exception ex)
                    {
                        await _auditWriterMock.Object.AuditFailedAsync(
                            AuditCategory.Client,
                            AuditAction.SetEnabled,
                            "client-123",
                            "Resolved Client Display Name",
                            ex,
                            CancellationToken.None);
                        throw;
                    }
                },
                CancellationToken.None));

        Assert.Same(expected, thrown);
        AdminAuditEvent singleEvent = Assert.Single(writtenEvents);
        Assert.Equal("client-123", singleEvent.TargetId);
        Assert.Equal("Resolved Client Display Name", singleEvent.TargetName);
        Assert.Equal(AuditOutcome.Failed, singleEvent.Outcome);
        Assert.Equal(AuditReasonCode.PersistenceFailure, singleEvent.ReasonCode);
        Assert.Equal("Unexpected error (InvalidOperationException)", singleEvent.Details);
    }

    [Fact]
    public async Task ExecuteAuditedAsync_WithExplicitMarkerOverride_PreservesInnermostCatchPrecedence()
    {
        const string customMarker = "MarketConnect.Admin.Audit.ClientCreate.Failed";
        var expected = new InvalidOperationException("Constraint failure");
        var writtenEvents = new List<AdminAuditEvent>();
        _auditWriterMock
            .Setup(w => w.WriteAsync(It.IsAny<AdminAuditEvent>(), It.IsAny<CancellationToken>()))
            .Callback<AdminAuditEvent, CancellationToken>((e, _) => writtenEvents.Add(e))
            .Returns(Task.CompletedTask);

        InvalidOperationException thrown = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _auditWriterMock.Object.ExecuteAuditedAsync<bool>(
                AuditCategory.Client,
                AuditAction.Create,
                "client-new",
                "client-new",
                async () =>
                {
                    try
                    {
                        throw expected;
                    }
                    catch (Exception ex)
                    {
                        await _auditWriterMock.Object.AuditFailedAsync(
                            AuditCategory.Client,
                            AuditAction.Create,
                            "client-new",
                            "New Client Name",
                            ex,
                            CancellationToken.None,
                            customMarker);
                        throw;
                    }
                },
                CancellationToken.None,
                customMarker));

        Assert.Same(expected, thrown);
        AdminAuditEvent singleEvent = Assert.Single(writtenEvents);
        Assert.Equal("New Client Name", singleEvent.TargetName);
        Assert.True(expected.Data.Contains(customMarker));
    }
}
