using MarketConnect.Data;
using MarketConnect.Domain;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace MarketConnect.App.Pages;

public sealed class ActivityDetailModel(SharingProfiles profiles, VerificationWorkflow workflow, Discovery discovery,
    MarketConnectDbContext db) : PageModel
{
    public string Heading { get; private set; } = "Activity";
    public string? Summary { get; private set; }
    public DateTimeOffset At { get; private set; }

    public async Task<IActionResult> OnGetAsync(long id, CancellationToken ct)
    {
        if (await profiles.EnsureAsync(User, ct) is not { } member) return Forbid();
        var entry = await workflow.Feed(member.Id).SingleOrDefaultAsync(a => a.Id == id, ct);
        if (entry == null) return NotFound();

        Summary = entry.Summary;
        At = entry.At;
        switch (entry.Target)
        {
            case ActivityTarget.Verification:
                return RedirectToPage("/Verification", null, entry.CaseId is Guid caseId ? $"case-{caseId}" : "Address");
            case ActivityTarget.Request:
                return RedirectToPage("/Requests/Details", new { id = entry.TargetId });
            case ActivityTarget.Exchange:
                return RedirectToPage("/Exchanges/Details", new { id = entry.TargetId });
            case ActivityTarget.Reinstatement:
                return RedirectToPage("/Listings/Mine");
            case ActivityTarget.Warning:
                Heading = "Formal warning";
                // The alert summary is capped at 300 characters, so show the full recorded reason.
                string? reason = await db.ModerationWarnings.AsNoTracking()
                    .Where(w => w.Id == entry.TargetId && w.MemberProfileId == member.Id)
                    .Select(w => w.Reason)
                    .SingleOrDefaultAsync(ct);
                if (reason != null) Summary = $"Formal warning: {reason}";
                break;
            case ActivityTarget.ReportOutcome:
                Heading = "Report outcome";
                break;
            case ActivityTarget.Listing or ActivityTarget.ListingRemoval or ActivityTarget.ListingResubmit:
                return await OpenListingAsync(member.Id, entry.TargetId, ct);
        }
        return Page();
    }

    private async Task<IActionResult> OpenListingAsync(Guid memberId, Guid? id, CancellationToken ct)
    {
        var listing = await db.Listings.AsNoTracking().SingleOrDefaultAsync(l => l.Id == id && l.OwnerId == memberId, ct);
        if (listing == null)
        {
            Heading = "Listing unavailable";
            return Page();
        }

        // Resolve current state so older approvals still lead to the removal notice after removal.
        if (listing.ModerationStatus == ListingModerationStatus.ModerationRemoved)
            return RedirectToPage("/Listings/Removed", new { id });
        if (listing.ModerationStatus == ListingModerationStatus.SoftRemoved)
        {
            bool awaitingReview = await db.ModerationCases.AnyAsync(c =>
                c.SubjectId == id && c.SubjectKind == ReportSubjectKind.Listing &&
                (c.State == ModerationCaseState.Open || c.State == ModerationCaseState.Escalated ||
                 c.State == ModerationCaseState.PendingResubmissionReview), ct);
            return RedirectToPage(awaitingReview || listing.Expired(discovery.Today) ? "/Listings/Removed" : "/Listings/Edit",
                new { id });
        }
        return listing.IsPubliclyVisible(discovery.Today)
            ? RedirectToPage("/Listings/Details", new { id })
            : RedirectToPage("/Listings/Mine");
    }
}
