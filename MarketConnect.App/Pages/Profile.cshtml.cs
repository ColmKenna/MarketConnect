using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace MarketConnect.App.Pages;

public sealed class ProfileModel(SharingProfiles profiles, ProfilePrivacy privacy, ILogger<ProfileModel> logger) : PageModel
{
    public ProfileSummary? Profile { get; private set; }
    public MarketConnect.Domain.SharingProfile? Viewer { get; private set; }
    public bool IsOwner { get; private set; }
    public bool IsPrivate { get; private set; }
    public bool SaveFailed { get; private set; }
    public bool PreferenceUnavailable { get; private set; }

    [TempData]
    public bool Saved { get; set; }

    public async Task<IActionResult> OnPostAsync([FromRoute] Guid id, [FromForm] bool? isPrivate,
        CancellationToken ct)
    {
        if (!ModelState.IsValid || isPrivate == null) return BadRequest();
        var result = await privacy.ChangeAsync(User, id, isPrivate.Value, ct);
        switch (result)
        {
            case PrivacyResult.Saved:
                Saved = true;
                return RedirectToPage(new { id });
            case PrivacyResult.Denied:
                return StatusCode(StatusCodes.Status403Forbidden);
            case PrivacyResult.SaveFailed:
                ModelState.Clear();
                SaveFailed = true;
                Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
                try
                {
                    return await OnGetAsync(id, ct);
                }
                catch (Exception ex) when (ProfilePrivacy.IsStorageFailure(ex))
                {
                    logger.LogError(ex, "Could not confirm the stored privacy preference after a failed save");
                    return Unavailable();
                }
            default:
                return Unavailable();
        }
    }

    private IActionResult Unavailable()
    {
        Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
        PreferenceUnavailable = true;
        return Page();
    }

    public async Task<IActionResult> OnGetAsync(Guid id, CancellationToken ct)
    {
        var owner = await profiles.EnsureAsync(User, ct);
        if (owner == null)
        {
            Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
            return Page();
        }

        IsOwner = owner.Id == id;
        Viewer = owner;
        IsPrivate = IsOwner && owner.IsPrivate;
        Profile = IsOwner
            ? new ProfileSummary(owner.ProfileName, owner.IsVerified)
            : await profiles.ReadAsync(id, ct);
        if (Profile == null) return NotFound();
        return Page();
    }
}
