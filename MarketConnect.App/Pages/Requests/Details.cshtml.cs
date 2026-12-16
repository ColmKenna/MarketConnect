using MarketConnect.Data;
using MarketConnect.Domain;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace MarketConnect.App.Pages.Requests;

public sealed class DetailsModel(SharingProfiles profiles, RequestWorkflow requests, ILogger<DetailsModel> logger)
    : PageModel
{
    // Null only when a failed save is followed by a failed reload.
    public RequestSummary? Summary { get; private set; }
    public bool IsSharer { get; private set; }
    public MemberSummaryView? Seeker { get; private set; }
    public bool SaveFailed { get; private set; }
    [BindProperty(SupportsGet = true)] public bool ConfirmDecline { get; set; }
    // The request version the Sharer reviewed. After a failed save it stays the one they confirmed.
    [BindProperty] public Guid Version { get; set; }

    public bool CanDecline => IsSharer && Summary is { State: RequestState.Open } open && open.ExpiresAt > requests.Now;

    public async Task<IActionResult> OnGetAsync(Guid id, CancellationToken ct)
    {
        if (await profiles.EnsureAsync(User, ct) is not { } member) return Forbid();
        // Anyone other than the Seeker and the Sharer sees the same 404 as a request that doesn't exist.
        if (!await LoadAsync(member, id, ct)) return NotFound();
        Version = Summary!.Version;
        ConfirmDecline &= CanDecline;
        return Page();
    }

    public async Task<IActionResult> OnPostDeclineAsync(Guid id, CancellationToken ct)
    {
        if (await profiles.EnsureAsync(User, ct) is not { } member) return Forbid();
        RequestActionOutcome outcome;
        try
        {
            outcome = await requests.DeclineAsync(member.Id, id, Version, ct);
        }
        catch (Exception ex) when (ProfilePrivacy.IsStorageFailure(ex))
        {
            logger.LogError(ex, "Could not decline a listing request");
            try { await LoadAsync(member, id, ct); }
            catch (Exception reload) when (ProfilePrivacy.IsStorageFailure(reload)) { Summary = null; }
            SaveFailed = true;
            ConfirmDecline = true;
            Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
            return Page();
        }

        if (outcome == RequestActionOutcome.NotFound) return NotFound();
        TempData["Notice"] = outcome switch
        {
            RequestActionOutcome.Done => "Request declined.",
            RequestActionOutcome.Expired => "This request has already expired.",
            RequestActionOutcome.NoLongerActive => "This request is no longer active.",
            _ => "This request changed. Check it before declining."
        };
        return RedirectToPage("/Requests/Details", new { id });
    }

    private async Task<bool> LoadAsync(SharingProfile member, Guid id, CancellationToken ct)
    {
        if (await requests.LoadForPartyAsync(member.Id, id, ct) is not { } request) return false;
        Summary = request;
        IsSharer = request.SharerId == member.Id;
        if (IsSharer)
            Seeker = new MemberSummaryView(request.SeekerId, request.SeekerName, request.SeekerTrust,
                Localities.Get(request.SeekerResidence), Localities.Get(member.ResidentialLocalityId), SignedIn: true,
                ExplainMissingDistance: true);
        return true;
    }
}
