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
        && configuration.GetValue<bool>("Features:Handover");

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
        try
        {
            member = await profiles.EnsureAsync(User, ct);
            if (member == null) return Forbid();
            if (member.Suspended) return Redirect("/Suspended");

            if (!ModelState.IsValid)
            {
                if (await reviews.LoadAsync(member.Id, id, ct) is not { } loaded) return NotFound();
                Review = loaded;
                ApplyValidationErrors(loaded);
                return Page();
            }

            var outcome = await reviews.SaveAsync(member.Id, id, Version, Input, ct);
            return await ShowOutcomeAsync(member.Id, id, outcome, ct);
        }
        catch (Exception ex) when (ProfilePrivacy.IsStorageFailure(ex))
        {
            // Covers the save and the reload after a refused save, so the Member's input is kept either way.
            logger.LogError(ex, "Could not save or reload review for exchange {ExchangeId}", id);
            try { if (member != null) Review = await reviews.LoadAsync(member.Id, id, ct); }
            catch (Exception reload) when (ProfilePrivacy.IsStorageFailure(reload)) { Review = null; }
            SaveFailed = true;
            Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
            return Page();
        }
    }

    private async Task<IActionResult> ShowOutcomeAsync(Guid memberId, Guid id, ReviewOutcome outcome,
        CancellationToken ct)
    {
        if (outcome == ReviewOutcome.Saved)
        {
            TempData["Notice"] = "Review saved.";
            return RedirectToPage("/Exchanges/Review", new { id });
        }
        if (outcome == ReviewOutcome.NotFound) return NotFound();

        // Refused saves re-render the page from fresh state.
        if (await reviews.LoadAsync(memberId, id, ct) is not { } view) return NotFound();
        Review = view;
        switch (outcome)
        {
            case ReviewOutcome.Invalid:
                ApplyValidationErrors(view);
                break;
            case ReviewOutcome.Conflict:
                Conflict = true;
                ModelState.Clear();
                if (view.Own is { } own) PopulateFrom(own);
                else Version = null;
                Response.StatusCode = StatusCodes.Status409Conflict;
                break;
            case ReviewOutcome.Closed:
                WindowClosed = true;
                Response.StatusCode = StatusCodes.Status409Conflict;
                break;
        }
        return Page();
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
            ItemCondition = own.ItemCondition,
            Feedback = own.Feedback
        };
    }

    private void ApplyValidationErrors(ReviewView view)
    {
        foreach (var error in ReviewWorkflow.Validate(Input, view.IsSeeker, view.Kind))
        {
            var key = $"{nameof(Input)}.{error.Field}";
            // Replace low-level binding errors (e.g. non-numeric score) with the domain message while preserving attempted value.
            if (ModelState.TryGetValue(key, out var entry)) entry.Errors.Clear();
            ModelState.AddModelError(key, error.Message);
        }
    }
}
