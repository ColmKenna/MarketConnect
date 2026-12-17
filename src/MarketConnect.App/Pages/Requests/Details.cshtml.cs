using MarketConnect.Data;
using MarketConnect.Domain;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace MarketConnect.App.Pages.Requests;

public enum RequestAction { Decline, KeepOpen, Accept }

public sealed class DetailsModel(SharingProfiles profiles, RequestWorkflow requests, ReviewWorkflow reviews,
    ILogger<DetailsModel> logger)
    : PageModel
{
    // Null only when a failed save is followed by a failed reload.
    public RequestSummary? Summary { get; private set; }
    public bool IsSharer { get; private set; }
    public MemberSummaryView? Seeker { get; private set; }
    // The action whose save failed, so the page offers it again.
    public RequestAction? FailedAction { get; private set; }
    public bool SaveFailed => FailedAction != null;
    [BindProperty(SupportsGet = true)] public bool ConfirmDecline { get; set; }
    [BindProperty(SupportsGet = true)] public bool ConfirmAccept { get; set; }
    // The request version the party acted on. After a failed save it stays the one they submitted.
    [BindProperty] public Guid Version { get; set; }

    public DateTimeOffset Now { get; } = requests.Now;
    public bool IsOpen => Summary is { State: RequestState.Open } open && open.ExpiresAt > Now;
    public bool CanDecline => IsSharer && IsOpen;
    // Another request's exchange holds the listing, so this one waits.
    public bool OnHold => IsOpen && Summary!.HeldByAnother;
    public bool CanAccept => IsSharer && IsOpen && !Summary!.HeldByAnother;
    public bool CanKeepOpen => !IsSharer && Summary is { State: RequestState.Open } open
        && RequestRules.InKeepOpenWindow(open.ExpiresAt, Now);

    public async Task<IActionResult> OnGetAsync(Guid id, CancellationToken ct)
    {
        if (await profiles.EnsureAsync(User, ct) is not { } member) return Forbid();
        // Anyone other than the Seeker and the Sharer sees the same 404 as a request that doesn't exist.
        if (!await LoadAsync(member, id, ct)) return NotFound();
        Version = Summary!.Version;
        ConfirmDecline &= CanDecline;
        ConfirmAccept &= CanAccept;
        return Page();
    }

    public Task<IActionResult> OnPostDeclineAsync(Guid id, CancellationToken ct) =>
        ActAsync(id, RequestAction.Decline,
            async member => new RequestActionResult(await requests.DeclineAsync(member, id, Version, ct)), ct);

    public Task<IActionResult> OnPostKeepOpenAsync(Guid id, CancellationToken ct) =>
        ActAsync(id, RequestAction.KeepOpen,
            async member => new RequestActionResult(await requests.KeepOpenAsync(member, id, Version, ct)), ct);

    public Task<IActionResult> OnPostAcceptAsync(Guid id, CancellationToken ct) =>
        ActAsync(id, RequestAction.Accept, member => requests.AcceptAsync(member, id, Version, ct), ct);

    private async Task<IActionResult> ActAsync(Guid id, RequestAction action,
        Func<Guid, Task<RequestActionResult>> act, CancellationToken ct)
    {
        if (await profiles.EnsureAsync(User, ct) is not { } member) return Forbid();
        RequestActionResult result;
        try
        {
            result = await act(member.Id);
        }
        catch (Exception ex) when (ProfilePrivacy.IsStorageFailure(ex))
        {
            logger.LogError(ex, "Could not save a listing request action {Action}", action);
            try { await LoadAsync(member, id, ct); }
            catch (Exception reload) when (ProfilePrivacy.IsStorageFailure(reload)) { Summary = null; }
            FailedAction = action;
            ConfirmDecline = action == RequestAction.Decline;
            ConfirmAccept = action == RequestAction.Accept;
            Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
            return Page();
        }

        var outcome = result.Outcome;
        if (outcome == RequestActionOutcome.NotFound) return NotFound();
        if (result.ExchangeId is { } exchangeId)
        {
            TempData["Notice"] = "Request accepted. Agree the terms in your exchange.";
            return RedirectToPage("/Exchanges/Details", new { id = exchangeId });
        }
        if (outcome == RequestActionOutcome.Done && action == RequestAction.KeepOpen)
        {
            // The save has committed, so a failed read only loses the date from the confirmation.
            var expires = await TryReadExpiryAsync(member.Id, id, ct);
            TempData["Notice"] = expires is { } until ? $"Kept open until {RequestDisplay.IrishTime(until)}." : "Kept open for another 7 days.";
            return RedirectToPage("/Requests/Details", new { id });
        }
        TempData["Notice"] = (outcome, action) switch
        {
            (RequestActionOutcome.Done, _) => "Request declined.",
            (RequestActionOutcome.Held, _) => "This listing is held for another exchange. You can accept this request once that exchange ends.",
            (RequestActionOutcome.Expired, _) => "This request has already expired.",
            (RequestActionOutcome.NoLongerActive, _) => "This request is no longer active.",
            (RequestActionOutcome.TooEarly, _) => "You can keep a request open once it has 24 hours or less left.",
            (_, RequestAction.Decline) => "This request changed. Check it before declining.",
            (_, RequestAction.Accept) => "This request changed. Check it before accepting.",
            _ => "This request changed. Check it and try again."
        };
        return RedirectToPage("/Requests/Details", new { id });
    }

    private async Task<DateTimeOffset?> TryReadExpiryAsync(Guid memberId, Guid id, CancellationToken ct)
    {
        try { return (await requests.LoadForPartyAsync(memberId, id, ct))?.ExpiresAt; }
        catch (Exception ex) when (ProfilePrivacy.IsStorageFailure(ex)) { return null; }
    }

    private async Task<bool> LoadAsync(SharingProfile member, Guid id, CancellationToken ct)
    {
        if (await requests.LoadForPartyAsync(member.Id, id, ct) is not { } request) return false;
        Summary = request;
        IsSharer = request.SharerId == member.Id;
        if (IsSharer)
            Seeker = new MemberSummaryView(request.SeekerId, request.SeekerName, request.SeekerTrust,
                Localities.Get(request.SeekerResidence), Localities.Get(member.ResidentialLocalityId), SignedIn: true,
                ExplainMissingDistance: true)
            {
                Reputation = await reviews.SummaryForAsync(request.SeekerId, ct)
            };
        return true;
    }
}
