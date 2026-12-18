using System.Security.Claims;
using MarketConnect.Admin.Data;
using MarketConnect.Admin.Services.AuditLogs;
using MarketConnect.Data;
using MarketConnect.Domain;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace MarketConnect.Admin;

public sealed class SuspensionAdministration(UserManager<ApplicationUser> users, IConfiguration config,
    MarketConnectDbContext db, ModerationWorkflow workflow, ICounterpartySuspensionNotifier notifier, IAuditWriter audit)
{
    private string Issuer => config["Registration:Authority"]?.TrimEnd('/') ?? "";

    public IQueryable<SharingProfile> Members(ClaimsPrincipal user)
    {
        var actor = users.GetUserId(user);
        if (!user.IsInRole(Config.SysAdminRole) || string.IsNullOrWhiteSpace(actor) || string.IsNullOrWhiteSpace(Issuer))
            return db.Profiles.Where(_ => false);
        return db.Profiles.AsNoTracking().Where(p => p.Issuer == Issuer && p.Subject != actor);
    }

    public IQueryable<ModerationCase> Escalations(ClaimsPrincipal user)
    {
        var actor = users.GetUserId(user);
        var members = Members(user);
        return db.ModerationCases.AsNoTracking().Where(c => c.State == ModerationCaseState.Escalated &&
            (c.SubjectKind == ReportSubjectKind.Profile || c.SubjectKind == ReportSubjectKind.Conversation) && members.Any(m => m.Id == c.SubjectOwnerId) &&
            !c.Reports.Any(r => db.Profiles.Any(p => p.Id == r.ReporterProfileId && p.Issuer == Issuer && p.Subject == actor)));
    }

    public async Task<bool> DecideAsync(ClaimsPrincipal user, Guid id, Guid? caseId, Guid? suspensionId,
        string? decision, string? reason, CancellationToken ct)
    {
        var outcome = AuditOutcome.Failed;
        try
        {
            var actor = users.GetUserId(user);
            bool saved = user.IsInRole(Config.SysAdminRole) && !string.IsNullOrWhiteSpace(actor) &&
                await ApplyDecisionAsync(actor, id, caseId, suspensionId, decision, reason, ct);
            outcome = saved ? AuditOutcome.Succeeded : AuditOutcome.Denied;
            return saved;
        }
        finally
        {
            await audit.WriteAsync(new AdminAuditEvent(AuditCategory.User, AuditAction.Update, outcome,
                outcome == AuditOutcome.Succeeded ? AuditReasonCode.Succeeded :
                outcome == AuditOutcome.Denied ? AuditReasonCode.ValidationFailed : new AuditReasonCode("SuspensionFailed"),
                TargetId: id.ToString(), Details: "Member suspension decision"));
        }
    }

    private Task<bool> ApplyDecisionAsync(string actor, Guid id, Guid? caseId, Guid? suspensionId,
        string? decision, string? reason, CancellationToken ct)
    {
        return (decision, caseId, suspensionId) switch
        {
            ("suspend", _, null) => workflow.SuspendMemberAsync(actor, Issuer, id, caseId, reason, notifier, ct),
            ("reinstate", null, Guid current) => workflow.ReinstateMemberAsync(actor, Issuer, id, current, reason, ct),
            ("warn", Guid warning, null) => workflow.ResolveEscalationAsync(actor, Issuer, id, warning, EscalationDecision.Warn, reason, ct),
            ("return", Guid returned, null) => workflow.ResolveEscalationAsync(actor, Issuer, id, returned, EscalationDecision.Return, reason, ct),
            _ => Task.FromResult(false)
        };
    }
}
