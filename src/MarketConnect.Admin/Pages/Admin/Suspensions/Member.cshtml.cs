using MarketConnect.Admin.Data;
using MarketConnect.Admin.Pages.Shared;
using MarketConnect.Data;
using MarketConnect.Domain;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace MarketConnect.Admin.Pages.Admin.Suspensions;

[RequiresSharingSchema, ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class MemberModel(SuspensionAdministration admin, MarketConnectDbContext db) : PageModel
{
    public SharingProfile Member { get; private set; } = null!;
    public ModerationCase? Escalation { get; private set; }
    public ConflictBannerModel? Conflict { get; private set; }
    public Guid? SuspensionId { get; private set; }
    [BindProperty] public string? Reason { get; set; }

    public async Task<IActionResult> OnGetAsync(Guid id, Guid? caseId, CancellationToken ct)
    {
        if (!ModelState.IsValid || await admin.Members(User).SingleOrDefaultAsync(m => m.Id == id, ct) is not { } member)
            return NotFound();
        Member = member;
        if (caseId.HasValue)
        {
            Escalation = await admin.Escalations(User).Include(c => c.Reports)
                .SingleOrDefaultAsync(c => c.Id == caseId && c.SubjectOwnerId == id, ct);
            if (Escalation == null) return NotFound();
        }
        else if (member.Suspended)
        {
            SuspensionId = await db.MemberSuspensions.Where(s => s.MemberProfileId == id && s.ReinstatedAt == null)
                .Select(s => (Guid?)s.Id).SingleOrDefaultAsync(ct);
        }
        return Page();
    }

    public async Task<IActionResult> OnPostAsync([FromRoute] Guid id, Guid? caseId, Guid? suspensionId,
        string? decision, CancellationToken ct)
    {
        if (!ModelState.IsValid) return BadRequest();
        if (!await admin.DecideAsync(User, id, caseId, suspensionId, decision, Reason, ct))
        {
            if (Reason?.Trim().Length > 500 || (decision != "reinstate" && string.IsNullOrWhiteSpace(Reason)))
            {
                var result = await OnGetAsync(id, caseId, ct);
                ModelState.AddModelError(nameof(Reason), decision == "reinstate"
                    ? "Keep the reinstatement note within 500 characters."
                    : "Enter a reason of 1 to 500 characters.");
                return result;
            }
            Conflict = new ConflictBannerModel(
                "Decision Unavailable",
                "This decision is no longer available. Refresh and review the Member.",
                "/Admin/Suspensions/Index",
                "Return to suspensions");
            PageResult conflictResult = Page();
            conflictResult.StatusCode = StatusCodes.Status409Conflict;
            return conflictResult;
        }
        TempData.SetStatusMessage(decision switch
        {
            "suspend" => "Member suspended.",
            "reinstate" => "Member reinstated.",
            "warn" => "Formal warning issued.",
            _ => "Case returned to the moderation queue."
        });
        return RedirectToPage("Index");
    }
}
