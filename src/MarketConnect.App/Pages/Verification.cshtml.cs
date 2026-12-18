using MarketConnect.Data;
using MarketConnect.Domain;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace MarketConnect.App.Pages;

[RequestSizeLimit(34 * 1024 * 1024)]
[RequestFormLimits(MemoryBufferThreshold = 34 * 1024 * 1024)]
public sealed class VerificationModel(SharingProfiles profiles, VerificationWorkflow workflow,
    HttpMemberSessionFreshness sessions, IConfiguration config, IWebHostEnvironment environment) : PageModel
{
    public SharingProfile Owner { get; private set; } = null!;
    public List<VerificationCase> History { get; private set; } = [];
    [TempData] public string? Message { get; set; }
    public string NameLink => config["Identity:Authority"]?.TrimEnd('/') + "/CorrectName";
    public bool Enabled => environment.IsDevelopment() || config.GetValue<bool>("Verification:StorageApproved");

    public async Task<IActionResult> OnGetAsync(CancellationToken ct)
    {
        var owner = await profiles.EnsureAsync(User, ct);
        if (owner == null) return Forbid();
        Owner = owner;
        History = await workflow.Cases.Where(x => x.OwnerId == owner.Id).OrderByDescending(x => x.Received).ToListAsync(ct);
        return Page();
    }

    private IActionResult Back(string message)
    {
        Message = message;
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostSubmitAsync(CheckType? kind, int? residence, CancellationToken ct)
    {
        if (!Enabled || kind == null || !ModelState.IsValid || !MemberAuthentication.TryGetSession(User, out var session)
            || await profiles.EnsureAsync(User, ct) is not { } owner) return BadRequest();
        try
        {
            var pages = await Evidence.Render(Request.Form.Files, ct);
            var error = await workflow.Submit(owner.Id, kind.Value, residence, pages,
                async () => await sessions.CheckAsync(session, ct) == MemberSessionState.Active);
            return Back(error ?? "Submitted. Your receipt appears in the history below.");
        }
        catch (InvalidDataException ex) { return Back(ex.Message); }
    }

    public async Task<IActionResult> OnPostWithdrawAsync(Guid id, bool confirm, CancellationToken ct)
    {
        if (await profiles.EnsureAsync(User, ct) is not { } owner) return Forbid();
        if (!ModelState.IsValid || !confirm) return Back("Confirm withdrawal first.");
        return Back(await workflow.Withdraw(owner.Id, id) ? "Withdrawn. Evidence deleted." : "Check the latest status below.");
    }

    public async Task<IActionResult> OnPostResidenceAsync(string? locality, bool move, bool confirm,
        Guid? pending, long? approval, CancellationToken ct)
    {
        if (await profiles.EnsureAsync(User, ct) is not { } owner) return Forbid();
        if (!ModelState.IsValid || move && !confirm) return Back("Confirm your move first.");
        if (Localities.Find(locality) is not { } place) return Back("Choose a residential town with its county.");
        if (approval != owner.AddressApproved?.UtcTicks ||
            !await workflow.Residence(owner.Id, place.Id, move, pending, owner.AddressApproved))
            return Back("Your status changed. Review it before trying again.");
        return Back(move ? "Move recorded. Submit address evidence now or later." : "Residential locality saved.");
    }
}
