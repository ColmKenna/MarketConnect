using MarketConnect.Data;
using MarketConnect.Domain;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace MarketConnect.App.Pages.Exchanges;

public sealed class ReviewModel(SharingProfiles profiles, ReviewWorkflow reviews,
    IWebHostEnvironment environment, IConfiguration configuration, ILogger<ReviewModel> logger)
    : PageModel
{
    public ReviewView? Review { get; private set; }
    public bool SaveFailed { get; private set; }
    public bool Conflict { get; private set; }
    public bool WindowClosed { get; private set; }

    public bool HandoverEnabled => environment.IsDevelopment()
        && configuration.GetValue<bool>("Features:ProduceHandover");

    [BindProperty] public ReviewInput Input { get; set; } = new();
    [BindProperty] public Guid? Version { get; set; }

    public async Task<IActionResult> OnGetAsync(Guid id, CancellationToken ct)
    {
        if (!HandoverEnabled) return NotFound();
        if (await profiles.EnsureAsync(User, ct) is not { } member) return Forbid();
        if (member.Suspended) return Redirect("/Suspended");
        if (await reviews.LoadAsync(member.Id, id, ct) is not { } view) return NotFound();

        Review = view;
        WindowClosed = view.WindowClosed && view.Own == null;
        if (view.Own is { } own) PopulateFrom(own);
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(Guid id, CancellationToken ct)
    {
        if (!HandoverEnabled) return NotFound();

        SharingProfile? member = null;
        ReviewOutcome outcome;
        try
        {
            member = await profiles.EnsureAsync(User, ct);
            if (member == null) return Forbid();
            if (member.Suspended) return Redirect("/Suspended");

            if (!ModelState.IsValid)
            {
                if (await reviews.LoadAsync(member.Id, id, ct) is not { } loaded) return NotFound();
                Review = loaded;
                ApplyValidationErrors(loaded.IsSeeker);
                return Page();
            }

            outcome = await reviews.SaveAsync(member.Id, id, Version, Input, ct);
        }
        catch (Exception ex) when (ProfilePrivacy.IsStorageFailure(ex))
        {
            logger.LogError(ex, "Could not save review for exchange {ExchangeId}", id);
            try { if (member != null) Review = await reviews.LoadAsync(member.Id, id, ct); }
            catch (Exception reload) when (ProfilePrivacy.IsStorageFailure(reload)) { Review = null; }
            SaveFailed = true;
            Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
            return Page();
        }

        switch (outcome)
        {
            case ReviewOutcome.NotFound:
                return NotFound();
            case ReviewOutcome.Invalid:
                if (await reviews.LoadAsync(member.Id, id, ct) is not { } invalidView) return NotFound();
                Review = invalidView;
                ApplyValidationErrors(invalidView.IsSeeker);
                return Page();
            case ReviewOutcome.Conflict:
                if (await reviews.LoadAsync(member.Id, id, ct) is not { } conflictView) return NotFound();
                Review = conflictView;
                Conflict = true;
                ModelState.Clear();
                if (conflictView.Own is { } own) PopulateFrom(own);
                else Version = null;
                Response.StatusCode = StatusCodes.Status409Conflict;
                return Page();
            case ReviewOutcome.Closed:
                if (await reviews.LoadAsync(member.Id, id, ct) is not { } closedView) return NotFound();
                Review = closedView;
                WindowClosed = true;
                Response.StatusCode = StatusCodes.Status409Conflict;
                return Page();
            default:
                TempData["Notice"] = "Review saved.";
                return RedirectToPage("/Exchanges/Review", new { id });
        }
    }

    private void PopulateFrom(SharingReview own)
    {
        Version = own.Version;
        Input = new ReviewInput
        {
            Overall = own.Overall,
            Communication = own.Communication,
            Punctuality = own.Punctuality,
            Respect = own.Respect,
            Accuracy = own.Accuracy,
            Quality = own.Quality,
            Feedback = own.Feedback
        };
    }

    private void ApplyValidationErrors(bool isSeeker)
    {
        foreach (var error in ReviewWorkflow.Validate(Input, isSeeker))
        {
            var key = $"{nameof(Input)}.{error.Field}";
            // Replace low-level binding errors (e.g. non-numeric score) with the domain message while preserving attempted value.
            if (ModelState.TryGetValue(key, out var entry)) entry.Errors.Clear();
            ModelState.AddModelError(key, error.Message);
        }
    }
}
