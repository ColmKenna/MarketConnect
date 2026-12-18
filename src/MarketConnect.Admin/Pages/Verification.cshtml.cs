using MarketConnect.Admin.Data;
using MarketConnect.Admin.Pages.Shared;
using MarketConnect.App;
using MarketConnect.Data;
using MarketConnect.Domain;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace MarketConnect.Admin.Pages;

[Authorize, RequiresSharingSchema, ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class VerificationModel(UserManager<ApplicationUser> users, VerificationWorkflow workflow,
    IConfiguration config) : PageModel
{
    private string Actor => users.GetUserId(User) ?? throw new UnauthorizedAccessException();
    private string Issuer => config["Registration:Authority"]?.TrimEnd('/') ?? throw new InvalidOperationException();
    public DateTimeOffset Now => workflow.Now;
    public List<VerificationCase> Queue { get; private set; } = [];
    public ReviewResult? Review { get; private set; }
    public ConflictBannerModel? Conflict { get; private set; }
    public string? RegisteredName { get; private set; }
    public string? Place => Localities.Get(Review?.Locality)?.Name;
    public static DateOnly Dublin(DateTimeOffset at) => DateOnly.FromDateTime(
        TimeZoneInfo.ConvertTimeBySystemTimeZoneId(at, "Europe/Dublin").DateTime);

    public async Task<IActionResult> OnGetAsync()
    {
        if (await workflow.Queue(Actor, Issuer) is not { } queue) return StatusCode(403);
        Queue = queue;
        return Page();
    }

    public async Task<IActionResult> OnPostOpenAsync(Guid id)
    {
        var held = await workflow.Review(Actor, Issuer, id, null, ReviewAction.Claim);
        if (held == null) return ConflictResult();
        Review = await workflow.Review(Actor, Issuer, id, held.Item.Claim, ReviewAction.View);
        if (Review != null && await users.FindByIdAsync(Review.Subject) is
            { RegistrationConsentUtc: not null, FullName: { } name })
        {
            RegisteredName = name;
            return Page();
        }
        // Nothing will render to exit this claim, so release it rather than lock the case for 15 minutes.
        await workflow.Review(Actor, Issuer, id, held.Item.Claim, ReviewAction.Exit);
        return ConflictResult();
    }

    private PageResult ConflictResult()
    {
        Conflict = new ConflictBannerModel(
            "Review Unavailable",
            "Review unavailable or changed.",
            "/Verification",
            "Refresh queue");
        PageResult result = Page();
        result.StatusCode = StatusCodes.Status409Conflict;
        return result;
    }

    public async Task<IActionResult> OnPostImageAsync(Guid id, Guid token, int position)
    {
        var result = await workflow.Review(Actor, Issuer, id, token, ReviewAction.Read, position: position);
        return result?.Image == null ? StatusCode(403) : File(result.Image, "image/jpeg");
    }

    public async Task<IActionResult> OnPostPulseAsync(Guid id, Guid token, bool active)
        => await workflow.Review(Actor, Issuer, id, token, active ? ReviewAction.Renew : ReviewAction.Check) == null
            ? StatusCode(403) : new NoContentResult();

    public async Task<IActionResult> OnPostFinishAsync(Guid id, Guid token, ReviewAction? action,
        string? reason, string? note, bool confirmed)
    {
        if (!ModelState.IsValid || action is not (ReviewAction.Exit or ReviewAction.Approve or ReviewAction.Reject))
            return BadRequest();
        if (await workflow.Review(Actor, Issuer, id, token, action.Value, reason, note, confirmed: confirmed) == null)
            return ConflictResult();
        return RedirectToPage();
    }
}
