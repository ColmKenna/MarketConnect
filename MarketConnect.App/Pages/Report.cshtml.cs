using MarketConnect.Data;
using MarketConnect.Domain;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace MarketConnect.App.Pages;

public sealed class ReportModel(MarketConnectDbContext db, SharingProfiles profiles, ModerationWorkflow workflow) : PageModel
{
    public static readonly IReadOnlyList<(ReportReason Value, string Label)> Reasons =
    [
        (ReportReason.UnsafeOrProhibited, "Unsafe or prohibited item"),
        (ReportReason.Misleading, "Misleading or dishonest information"),
        (ReportReason.HarassmentOrAbuse, "Harassment or abusive behaviour"),
        (ReportReason.SpamOrScam, "Spam or scam"),
        (ReportReason.Other, "Other (please explain)")
    ];

    public string SubjectLabel { get; private set; } = "";
    public string SubjectKindLabel { get; private set; } = "";
    public string? Back { get; private set; }
    public string? Error { get; private set; }

    [BindProperty] public ReportReason? Reason { get; set; }
    [BindProperty] public string? Detail { get; set; }
    [TempData] public bool Submitted { get; set; }

    public async Task<IActionResult> OnGetAsync(string kind, Guid id, string? back, CancellationToken ct)
    {
        if (!TryParseKind(kind, out ReportSubjectKind subjectKind)) return NotFound();
        Back = back;

        SharingProfile? viewer = await profiles.EnsureAsync(User, ct);
        if (viewer == null || viewer.Suspended) return Forbid();

        if (Submitted)
        {
            SubjectKindLabel = subjectKind == ReportSubjectKind.Listing ? "listing" : "Member";
            return Page();
        }

        return await LoadSubjectAsync(subjectKind, id, viewer.Id, ct);
    }

    public async Task<IActionResult> OnPostAsync(string kind, Guid id, string? back, CancellationToken ct)
    {
        if (!TryParseKind(kind, out ReportSubjectKind subjectKind)) return NotFound();
        Back = back;

        SharingProfile? viewer = await profiles.EnsureAsync(User, ct);
        if (viewer == null || viewer.Suspended) return Forbid();

        if (Reason == null)
        {
            IActionResult load = await LoadSubjectAsync(subjectKind, id, viewer.Id, ct);
            if (load is not PageResult) return load;
            Error = "Select a reason for your report.";
            return Page();
        }

        ReportSubmissionResult result = await workflow.SubmitReportAsync(viewer.Id, subjectKind, id, Reason.Value, Detail, ct);
        if (result.Forbidden) return Forbid();
        if (!result.Accepted)
        {
            IActionResult load = await LoadSubjectAsync(subjectKind, id, viewer.Id, ct);
            Error = result.Error;
            return load is PageResult ? Page() : load;
        }

        Submitted = true;
        return RedirectToPage(new { kind, id, back });
    }

    private async Task<IActionResult> LoadSubjectAsync(ReportSubjectKind subjectKind, Guid id, Guid viewerId, CancellationToken ct)
    {
        if (subjectKind == ReportSubjectKind.Listing)
        {
            var listing = await db.Listings.AsNoTracking()
                .Where(x => x.Id == id)
                .Select(x => new { x.Title, x.OwnerId, x.ModerationStatus, x.SuspensionHidden })
                .SingleOrDefaultAsync(ct);
            if (listing == null || listing.ModerationStatus == ListingModerationStatus.ModerationRemoved || listing.SuspensionHidden)
                return NotFound();
            if (listing.OwnerId == viewerId) return Forbid();

            SubjectKindLabel = "listing";
            SubjectLabel = listing.Title;
            return Page();
        }

        var profile = await db.Profiles.AsNoTracking()
            .Where(x => x.Id == id)
            .Select(x => new { x.Id, x.ProfileName })
            .SingleOrDefaultAsync(ct);
        if (profile == null) return NotFound();
        if (profile.Id == viewerId) return Forbid();

        SubjectKindLabel = "Member";
        SubjectLabel = profile.ProfileName;
        return Page();
    }

    private static bool TryParseKind(string kind, out ReportSubjectKind subjectKind)
    {
        if (string.Equals(kind, "listing", StringComparison.OrdinalIgnoreCase))
        {
            subjectKind = ReportSubjectKind.Listing;
            return true;
        }

        if (string.Equals(kind, "profile", StringComparison.OrdinalIgnoreCase))
        {
            subjectKind = ReportSubjectKind.Profile;
            return true;
        }

        subjectKind = default;
        return false;
    }
}
