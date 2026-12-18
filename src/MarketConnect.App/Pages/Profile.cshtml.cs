using MarketConnect.Data;
using MarketConnect.Domain;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace MarketConnect.App.Pages;

public sealed class ProfileModel(SharingProfiles profiles, ProfilePrivacy privacy, ILogger<ProfileModel> logger,
    ReviewWorkflow? reviews = null, Discovery? discovery = null) : PageModel
{
    public Guid ProfileId { get; private set; }
    public ProfileSummary? Profile { get; private set; }
    public SharingProfile? Viewer { get; private set; }
    public bool IsOwner { get; private set; }
    public bool IsPrivate { get; private set; }
    public bool SaveFailed { get; private set; }
    public bool PreferenceUnavailable { get; private set; }
    public PublishedReviewPage? Reviews { get; private set; }
    public bool ReviewsUnavailable { get; private set; }
    public Locality? ProfileLocation { get; private set; }
    public IReadOnlyList<Listing> Offers { get; private set; } = [];
    public IReadOnlyDictionary<Guid, DateOnly?> Holds { get; private set; } = new Dictionary<Guid, DateOnly?>();
    public DateOnly Today { get; private set; }
    public bool ListingsUnavailable { get; private set; }

    [BindProperty(SupportsGet = true)] public int ReviewPage { get; set; } = 1;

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
        ProfileId = id;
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
            ? new ProfileSummary(owner.ProfileName, owner.Trust)
            : await profiles.ReadAsync(id, ct);
        if (Profile == null) return NotFound();
        if (reviews != null)
        {
            try
            {
                Reviews = await reviews.PublishedForAsync(id, ReviewPage, ct: ct);
            }
            catch (Exception ex) when (ProfilePrivacy.IsStorageFailure(ex))
            {
                logger.LogWarning(ex, "Could not load published reviews for profile {ProfileId}", id);
                ReviewsUnavailable = true;
            }
        }
        if (discovery != null)
        {
            Today = discovery.Today;
            try
            {
                if (!IsOwner)
                {
                    ProfileLocation = await discovery.ProfileLocationAsync(id, ct);
                }
                Holds = await discovery.HoldsAsync(id, ct);
                Offers = await discovery.ProfileOffersAsync(id, ct);
            }
            catch (Exception ex) when (ProfilePrivacy.IsStorageFailure(ex))
            {
                logger.LogWarning(ex, "Could not load listings for profile {ProfileId}", id);
                ListingsUnavailable = true;
                Offers = [];
                Holds = new Dictionary<Guid, DateOnly?>();
            }
        }
        return Page();
    }
}
