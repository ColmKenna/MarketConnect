using MarketConnect.Admin.Data;
using MarketConnect.Admin.Pages.Shared;
using MarketConnect.Data;
using MarketConnect.Domain;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace MarketConnect.Admin.Pages.Moderation;

[Authorize, RequiresSharingSchema, ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class CaseModel(UserManager<ApplicationUser> users, ModerationWorkflow workflow, IConfiguration config) : PageModel
{
    private string Actor => users.GetUserId(User) ?? throw new UnauthorizedAccessException();
    private string Issuer => config["Registration:Authority"]?.TrimEnd('/') ?? "";

    public ModerationCaseDetail? Detail { get; private set; }
    public ConflictBannerModel? Conflict { get; private set; }
    public string? Error { get; private set; }
    // Staff user names for the Moderators in the conversation access list, keyed by staff id.
    public IReadOnlyDictionary<string, string> StaffNames { get; private set; } = new Dictionary<string, string>();

    private string? _draftHandler;
    private string? _draft;

    public async Task<IActionResult> OnGetAsync(Guid id, Guid? token, CancellationToken ct)
    {
        if (!await workflow.IsModeratorAsync(Actor)) return StatusCode(StatusCodes.Status403Forbidden);
        if (token == null) return ConflictResult();

        Detail = await workflow.GetCaseDetailAsync(Actor, Issuer, id, token.Value, ct);
        if (Detail == null) return ConflictResult();
        await LoadStaffNamesAsync();
        return Page();
    }

    // Only the claimant can open a reported conversation. The open is audited, and so is every page that shows it.
    public async Task<IActionResult> OnPostOpenConversationAsync(Guid id, Guid token, CancellationToken ct)
    {
        if (!await workflow.OpenConversationAsync(Actor, Issuer, id, token, ct))
            return ConflictResult();

        return RedirectToPage(null, null, new { id, token }, "conversation");
    }

    public async Task<IActionResult> OnPostClaimAsync(Guid id, CancellationToken ct)
    {
        if (!await workflow.IsModeratorAsync(Actor)) return StatusCode(StatusCodes.Status403Forbidden);

        ModerationCaseDetail? claimed = await workflow.ClaimCaseAsync(Actor, Issuer, id, ct);
        if (claimed == null) return ConflictResult();

        return RedirectToPage(new { id, token = claimed.ClaimToken });
    }

    public async Task<IActionResult> OnPostPulseAsync(Guid id, Guid token, CancellationToken ct) =>
        await workflow.RenewClaimAsync(Actor, Issuer, id, token, ct)
            ? new NoContentResult()
            : StatusCode(StatusCodes.Status403Forbidden);

    public async Task<IActionResult> OnPostReleaseAsync(Guid id, Guid token, CancellationToken ct)
    {
        await workflow.ReleaseClaimAsync(Actor, Issuer, id, token, ct);
        return RedirectToPage("Index");
    }

    public async Task<IActionResult> OnPostSeverityAsync(Guid id, Guid token, ModerationSeverity severity, CancellationToken ct)
    {
        if (!await workflow.AssignSeverityAsync(Actor, Issuer, id, token, severity, ct))
            return ConflictResult();

        TempData.SetStatusMessage($"Severity updated to {severity}.");
        return RedirectToPage(new { id, token });
    }

    public async Task<IActionResult> OnPostDismissAsync(Guid id, Guid token, string? reason, CancellationToken ct)
    {
        if (ReasonError(reason, "Provide a dismissal reason.") is { } error)
            return await ReloadWithDraftAsync(id, token, error, "Dismiss", reason, ct);

        if (!await workflow.DismissCaseAsync(Actor, Issuer, id, token, reason, ct))
            return ConflictResult();

        TempData.SetStatusMessage("Case dismissed and recorded in case history.");
        return RedirectToPage("Index");
    }

    public async Task<IActionResult> OnPostUpholdListingAsync(Guid id, Guid token, string? removalMode, string? reason, CancellationToken ct)
    {
        if (removalMode is not ("permanent" or "soft"))
            return await ReloadWithErrorAsync(id, token, "Choose permanent or soft removal.", ct);
        if (ReasonError(reason, "Provide a removal reason for the Sharer.") is { } error)
            return await ReloadWithDraftAsync(id, token, error, "UpholdListing", reason, ct);

        bool permanent = removalMode == "permanent";
        if (!await workflow.UpholdListingAsync(Actor, Issuer, id, token, permanent, reason, ct))
            return ConflictResult();

        TempData.SetStatusMessage(permanent
            ? "Listing permanently removed and parties alerted."
            : "Listing hidden pending Sharer revision and parties alerted.");
        return RedirectToPage("Index");
    }

    public async Task<IActionResult> OnPostReviewResubmissionAsync(Guid id, Guid token, bool approve, string? reason, CancellationToken ct)
    {
        if (!approve && ReasonError(reason, "Provide a removal reason when rejecting a resubmission.") is { } error)
            return await ReloadWithDraftAsync(id, token, error, "ReviewResubmission", reason, ct);

        if (!await workflow.ReviewResubmissionAsync(Actor, Issuer, id, token, approve, reason, ct))
            return ConflictResult();

        TempData.SetStatusMessage(approve
            ? "Revised listing approved and restored."
            : "Revised listing rejected and permanently removed.");
        return RedirectToPage("Index");
    }

    public async Task<IActionResult> OnPostWarnAsync(Guid id, Guid token, string? reason, CancellationToken ct)
    {
        if (ReasonError(reason, "Provide a formal warning reason.") is { } error)
            return await ReloadWithDraftAsync(id, token, error, "Warn", reason, ct);

        if (!await workflow.IssueWarningAsync(Actor, Issuer, id, token, reason, ct))
            return ConflictResult();

        TempData.SetStatusMessage("Formal warning recorded and parties alerted.");
        return RedirectToPage("Index");
    }

    public async Task<IActionResult> OnPostEscalateAsync(Guid id, Guid token, string? escalationNote, CancellationToken ct)
    {
        if (ReasonError(escalationNote, "Provide an escalation note for the Administrator.") is { } error)
            return await ReloadWithDraftAsync(id, token, error, "Escalate", escalationNote, ct);

        if (!await workflow.EscalateCaseAsync(Actor, Issuer, id, token, escalationNote, ct))
            return ConflictResult();

        TempData.SetStatusMessage("Case escalated to Administrator for suspension review.");
        return RedirectToPage("Index");
    }

    // What the Moderator typed into a form that failed validation, so the page can show it again.
    public string? DraftFor(string handler) => handler == _draftHandler ? _draft : null;

    // Browsers submit each line break as two characters, so a reason can pass the textarea's
    // maxlength and still exceed the server limit.
    private static string? ReasonError(string? reason, string missingMessage) =>
        string.IsNullOrWhiteSpace(reason) ? missingMessage :
        reason.Trim().Length > ModerationWorkflow.ReasonMaxLength
            ? $"Keep this to {ModerationWorkflow.ReasonMaxLength} characters or fewer. Line breaks count as two."
            : null;

    private Task<IActionResult> ReloadWithDraftAsync(Guid id, Guid token, string message, string handler, string? draft, CancellationToken ct)
    {
        _draftHandler = handler;
        _draft = draft;
        return ReloadWithErrorAsync(id, token, message, ct);
    }

    private async Task<IActionResult> ReloadWithErrorAsync(Guid id, Guid token, string message, CancellationToken ct)
    {
        Detail = await workflow.GetCaseDetailAsync(Actor, Issuer, id, token, ct);
        if (Detail == null) return ConflictResult();
        await LoadStaffNamesAsync();
        Error = message;
        return Page();
    }

    private async Task LoadStaffNamesAsync()
    {
        var names = new Dictionary<string, string>();
        foreach (var actor in Detail!.ConversationAccess.Select(a => a.Actor).Distinct())
            names[actor] = (await users.FindByIdAsync(actor))?.UserName ?? actor;
        StaffNames = names;
    }

    private PageResult ConflictResult()
    {
        Conflict = new ConflictBannerModel(
            "Case Claim Unavailable",
            "Case claim expired, changed, or unavailable.",
            "/Moderation/Index",
            "Return to moderation queue");
        PageResult result = Page();
        result.StatusCode = StatusCodes.Status409Conflict;
        return result;
    }
}
