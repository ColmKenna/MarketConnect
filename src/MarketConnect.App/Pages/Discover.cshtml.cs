using MarketConnect.Data;
using MarketConnect.Domain;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace MarketConnect.App.Pages;

[AllowAnonymous]
public sealed class DiscoverModel(Discovery discovery, SharingProfiles profiles, ReviewWorkflow? reviews = null) : PageModel
{
    [BindProperty(SupportsGet = true)] public string? AreaName { get; set; }
    [BindProperty(SupportsGet = true)] public string? Keyword { get; set; }
    [BindProperty(SupportsGet = true)] public OfferKind? Kind { get; set; }
    [BindProperty(SupportsGet = true)] public int Radius { get; set; } = 10;
    // Leaves out items on loan, which otherwise show when they are due back.
    [BindProperty(SupportsGet = true)] public bool AvailableNow { get; set; }
    [BindProperty(SupportsGet = true)] public int Batch { get; set; } = 1;
    public static int[] Radii => [10, 25, 50, 100];
    public List<OfferView>? Results { get; private set; }
    public bool More { get; private set; }
    public SharingProfile? Viewer { get; private set; }
    public string? Error { get; private set; }

    public async Task OnGetAsync(CancellationToken ct)
    {
        try
        {
            if (User.Identity?.IsAuthenticated == true) Viewer = await profiles.EnsureAsync(User, ct);
            if (!Request.Query.ContainsKey(nameof(AreaName))) AreaName = Localities.Get(Viewer?.LocalityId)?.Name;
            if (AreaName == null && !Request.Query.ContainsKey(nameof(AreaName))) return;
            var origin = Localities.Find(AreaName);
            var fieldErrors = ValidateFilters(origin);
            if (fieldErrors.Count > 0 || !ModelState.IsValid)
            {
                ModelState.AddFieldErrors(fieldErrors);
                Error = "Choose a recognised town and county and check the filters.";
                return;
            }
            await LoadResultsAsync(origin!, ct);
        }
        catch (Exception ex) when (ProfilePrivacy.IsStorageFailure(ex))
        {
            Response.StatusCode = 503;
            Error = "Search is temporarily unavailable. Try again with the same choices.";
        }
    }

    private List<FieldError> ValidateFilters(Locality? origin)
    {
        List<FieldError> errors = [];
        if (origin == null)
            errors.Add(new(nameof(AreaName), "Select a recognised town and county."));
        if (Keyword?.Length > 100)
            errors.Add(new(nameof(Keyword), "Keep the search keyword to 100 characters or fewer."));
        if ((Kind is { } kind && !Enum.IsDefined(kind)) || HasModelStateError(nameof(Kind)))
            errors.Add(new(nameof(Kind), "Select a valid listing kind."));
        if (!Radii.Contains(Radius) || HasModelStateError(nameof(Radius)))
            errors.Add(new(nameof(Radius), "Select a valid search radius."));
        if (Batch is < 1 or > 10000 || HasModelStateError(nameof(Batch)))
            errors.Add(new("", "Choose a valid results page."));
        return errors;
    }

    private bool HasModelStateError(string key) =>
        ModelState.TryGetValue(key, out var entry) && entry.Errors.Count > 0;

    private async Task LoadResultsAsync(Locality origin, CancellationToken ct)
    {
        var offers = await discovery.SearchAsync(origin, Radius, Kind, Keyword, (Batch - 1) * 20, ct, AvailableNow);
        More = offers.Count > 20;
        var shown = offers.Take(20).ToList();
        var summaries = reviews == null ? [] : await reviews.SummariesForAsync(shown.Select(x => x.OwnerId).ToArray(), ct);
        var loans = AvailableNow ? [] : await discovery.LoanDueDatesAsync(shown.Select(x => x.Id).ToArray(), ct);
        Results = shown.Select(x => new OfferView(x, discovery.Today, origin, Viewer)
        {
            Reputation = summaries.GetValueOrDefault(x.OwnerId),
            Held = loans.ContainsKey(x.Id),
            OnLoanUntil = loans.TryGetValue(x.Id, out var due) ? due : null,
            HeadingLevel = 3
        }).ToList();
    }
}
