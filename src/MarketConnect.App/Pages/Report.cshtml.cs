using MarketConnect.Data;
using MarketConnect.Domain;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace MarketConnect.App.Pages;

public sealed class ReportModel(
    MarketConnectDbContext db,
    SharingProfiles profiles,
    Discovery discovery,
    ModerationWorkflow workflow) : PageModel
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
            SubjectKindLabel = KindLabel(subjectKind);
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
            ModelState.AddFieldErrors([new FieldError(nameof(Reason), Error)]);
            return Page();
        }

        ReportSubmissionResult result = await workflow.SubmitReportAsync(viewer.Id, subjectKind, id, Reason.Value, Detail, ct);
        if (result.Forbidden) return Forbid();
        if (!result.Accepted)
        {
            IActionResult load = await LoadSubjectAsync(subjectKind, id, viewer.Id, ct);
            Error = result.Error;
            if (result.FieldErrors.Count > 0)
            {
                ModelState.AddFieldErrors(result.FieldErrors);
            }
            else if (!string.IsNullOrEmpty(result.Error))
            {
                ModelState.AddFieldErrors([new FieldError("", result.Error)]);
            }
            return load is PageResult ? Page() : load;
        }

        Submitted = true;
        return RedirectToPage(new { kind, id, back });
    }

    private async Task<IActionResult> LoadSubjectAsync(ReportSubjectKind subjectKind, Guid id, Guid viewerId, CancellationToken ct)
    {
        if (subjectKind == ReportSubjectKind.Listing)
        {
            var listing = await discovery.Current
                .Where(x => x.Id == id)
                .Select(x => new { x.Title, x.OwnerId })
                .SingleOrDefaultAsync(ct);
            if (listing == null) return NotFound();
            if (listing.OwnerId == viewerId) return Forbid();

            SubjectKindLabel = KindLabel(subjectKind);
            SubjectLabel = listing.Title;
            return Page();
        }

        if (subjectKind == ReportSubjectKind.Conversation)
        {
            // Only the two parties can see, and so report, their conversation. Everyone else gets 404.
            var conversation = await (from e in db.Exchanges.AsNoTracking()
                                      join l in db.Listings on e.ListingId equals l.Id
                                      where e.Id == id && (e.SeekerId == viewerId || e.SharerId == viewerId)
                                      select new { l.Title, Other = e.SeekerId == viewerId ? e.SharerId : e.SeekerId })
                .SingleOrDefaultAsync(ct);
            if (conversation == null) return NotFound();
            string? name = await db.Profiles.AsNoTracking().Where(p => p.Id == conversation.Other)
                .Select(p => p.ProfileName).SingleOrDefaultAsync(ct);

            SubjectKindLabel = KindLabel(subjectKind);
            SubjectLabel = $"Your conversation with {ExchangeDisplay.Party(name)} about “{conversation.Title}”";
            return Page();
        }

        var profile = await db.Profiles.AsNoTracking()
            .Where(x => x.Id == id)
            .Select(x => new { x.Id, x.ProfileName })
            .SingleOrDefaultAsync(ct);
        if (profile == null) return NotFound();
        if (profile.Id == viewerId) return Forbid();

        SubjectKindLabel = KindLabel(subjectKind);
        SubjectLabel = profile.ProfileName;
        return Page();
    }

    private static string KindLabel(ReportSubjectKind kind) => kind switch
    {
        ReportSubjectKind.Listing => "listing",
        ReportSubjectKind.Conversation => "conversation",
        _ => "Member"
    };

    private static bool TryParseKind(string kind, out ReportSubjectKind subjectKind)
    {
        if (string.Equals(kind, "conversation", StringComparison.OrdinalIgnoreCase))
        {
            subjectKind = ReportSubjectKind.Conversation;
            return true;
        }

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
