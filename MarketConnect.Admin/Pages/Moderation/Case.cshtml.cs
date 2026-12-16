using MarketConnect.Admin.Data;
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
    public string? Error { get; private set; }

    public async Task<IActionResult> OnGetAsync(Guid id, Guid? token, CancellationToken ct)
    {
        if (!await workflow.IsModeratorAsync(Actor)) return StatusCode(StatusCodes.Status403Forbidden);
        if (token == null) return ConflictResult();

        Detail = await workflow.GetCaseDetailAsync(Actor, Issuer, id, token.Value, ct);
        return Detail == null ? ConflictResult() : Page();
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

        TempData["Notice"] = $"Severity updated to {severity}.";
        return RedirectToPage(new { id, token });
    }

    public async Task<IActionResult> OnPostDismissAsync(Guid id, Guid token, string? reason, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(reason))
            return await ReloadWithErrorAsync(id, token, "Provide a dismissal reason.", ct);

        if (!await workflow.DismissCaseAsync(Actor, Issuer, id, token, reason, ct))
            return ConflictResult();

        TempData["Notice"] = "Case dismissed and recorded in case history.";
        return RedirectToPage("Index");
    }

    public async Task<IActionResult> OnPostUpholdListingAsync(Guid id, Guid token, string? removalMode, string? reason, CancellationToken ct)
    {
        if (removalMode is not ("permanent" or "soft"))
            return await ReloadWithErrorAsync(id, token, "Choose permanent or soft removal.", ct);
        if (string.IsNullOrWhiteSpace(reason))
            return await ReloadWithErrorAsync(id, token, "Provide a removal reason for the Sharer.", ct);

        bool permanent = removalMode == "permanent";
        if (!await workflow.UpholdListingAsync(Actor, Issuer, id, token, permanent, reason, ct))
            return ConflictResult();

        TempData["Notice"] = permanent
            ? "Listing permanently removed and parties alerted."
            : "Listing hidden pending Sharer revision and parties alerted.";
        return RedirectToPage("Index");
    }

    public async Task<IActionResult> OnPostReviewResubmissionAsync(Guid id, Guid token, bool approve, string? reason, CancellationToken ct)
    {
        if (!approve && string.IsNullOrWhiteSpace(reason))
            return await ReloadWithErrorAsync(id, token, "Provide a removal reason when rejecting a resubmission.", ct);

        if (!await workflow.ReviewResubmissionAsync(Actor, Issuer, id, token, approve, reason, ct))
            return ConflictResult();

        TempData["Notice"] = approve
            ? "Revised listing approved and restored."
            : "Revised listing rejected and permanently removed.";
        return RedirectToPage("Index");
    }

    public async Task<IActionResult> OnPostWarnAsync(Guid id, Guid token, string? reason, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(reason))
            return await ReloadWithErrorAsync(id, token, "Provide a formal warning reason.", ct);

        if (!await workflow.IssueWarningAsync(Actor, Issuer, id, token, reason, ct))
            return ConflictResult();

        TempData["Notice"] = "Formal warning recorded and parties alerted.";
        return RedirectToPage("Index");
    }

    public async Task<IActionResult> OnPostEscalateAsync(Guid id, Guid token, string? escalationNote, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(escalationNote))
            return await ReloadWithErrorAsync(id, token, "Provide an escalation note for the Administrator.", ct);

        if (!await workflow.EscalateCaseAsync(Actor, Issuer, id, token, escalationNote, ct))
            return ConflictResult();

        TempData["Notice"] = "Case escalated to Administrator for suspension review.";
        return RedirectToPage("Index");
    }

    private async Task<IActionResult> ReloadWithErrorAsync(Guid id, Guid token, string message, CancellationToken ct)
    {
        Detail = await workflow.GetCaseDetailAsync(Actor, Issuer, id, token, ct);
        if (Detail == null) return ConflictResult();
        Error = message;
        return Page();
    }

    private static ContentResult ConflictResult() => new()
    {
        StatusCode = StatusCodes.Status409Conflict,
        ContentType = "text/html",
        Content = "<p>Case claim expired, changed, or unavailable. <a href='/Moderation'>Return to moderation queue</a></p>"
    };
}
