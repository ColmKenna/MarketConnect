using System.Security.Cryptography;
using System.Text.Json;
using MarketConnect.Data;
using MarketConnect.Domain;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace MarketConnect.App.Pages.Listings;

[RequestSizeLimit(34 * 1024 * 1024)]
public sealed class EditModel(MarketConnectDbContext db, SharingProfiles profiles, Discovery discovery,
    ProfileDenialWriter audit, IDataProtectionProvider protection, TimeProvider clock, ReviewWorkflow reviews,
    ModerationWorkflow? moderation = null) : PageModel
{
    private readonly ModerationWorkflow _moderation = moderation ?? new ModerationWorkflow(db, clock);
    private readonly IDataProtector _review = protection.CreateProtector("Listing.VisitorPreview.v1");
    [BindProperty] public OfferEditor Input { get; set; } = new();
    [BindProperty] public Guid Version { get; set; }
    [BindProperty] public Guid PublicationId { get; set; }
    [BindProperty] public OfferKind Kind { get; set; }
    [BindProperty] public string? Confirmation { get; set; }
    public OfferView? Preview { get; private set; }
    public string? SoftRemovalReason { get; private set; }
    // Set while the item is on loan. Its title, availability and due date are then managed by the loan.
    public DateOnly? OnLoanUntil { get; private set; }
    public DateOnly Today => discovery.Today;

    public async Task<IActionResult> OnGetAsync(Guid? id, OfferKind kind, CancellationToken ct)
    {
        if (!ModelState.IsValid) return BadRequest();
        var owner = await profiles.EnsureAsync(User, ct);
        if (owner == null) return Forbid();
        Kind = kind;
        PublicationId = Guid.NewGuid();
        Input.Pickup = Localities.Get(owner.LocalityId)?.Name ?? "";
        if (id == null) return Page();
        var offer = await Discovery.Summaries(db.Listings.Where(x => x.Id == id && x.OwnerId == owner.Id))
            .SingleOrDefaultAsync(ct);
        if (offer == null || offer.CollectedAt != null || offer.DeletedAt != null) return NotFound();
        if (offer.ModerationStatus == ListingModerationStatus.ModerationRemoved)
            return RedirectToPage("Removed", new { id = offer.Id });
        if (offer.Expired(Today)) return RedirectToPage("Mine");
        if (await CheckHoldAsync(offer, false, ct) is { } problem) return problem;
        if (offer.ModerationStatus == ListingModerationStatus.SoftRemoved)
        {
            bool awaitingReview = await AwaitingReviewAsync(offer.Id, ct);
            if (awaitingReview)
            {
                TempData["Notice"] = "This listing is already awaiting Moderator review.";
                return RedirectToPage("Mine");
            }
            SoftRemovalReason = offer.ModerationReason;
        }
        PopulateEditor(offer);
        return Page();
    }

    private void PopulateEditor(Listing offer)
    {
        Kind = offer.Kind;
        PublicationId = offer.Id;
        Version = offer.Version;
        Input = new OfferEditor
        {
            Title = offer.Title, Description = offer.Description, Pickup = Localities.Get(offer.PickupId)?.Name ?? "",
            Quantity = offer.Quantity, Unit = offer.Unit, SpoilBy = offer.SpoilBy,
            PhotoIds = offer.Photos.Select(p => p.Id).ToArray()
        };
    }

    public async Task<IActionResult> OnPostAsync(Guid? id, string? action, List<IFormFile> uploads,
        Guid[] remove, CancellationToken ct)
    {
        try
        {
            var owner = await profiles.EnsureAsync(User, ct);
            if (owner == null) return Forbid();
            if (PublicationId == Guid.Empty || (id != null && id != PublicationId)
                || !Enum.IsDefined(Kind)) return BadRequest();
            var prior = await db.Listings
                .SingleOrDefaultAsync(x => x.Id == PublicationId, ct);
            if (await CheckPriorAsync(prior, owner.Id, id.HasValue, ct) is { } problem) return problem;

            var now = clock.GetUtcNow();
            var (photos, priorPhotos, photoProblem) = await StagePhotosAsync(owner.Id, prior != null, uploads, remove, now, ct);
            if (photoProblem != null) return photoProblem;
            if (action == "revise") return Page();
            foreach (var error in Input.Errors(Kind, Today)) ModelState.AddModelError("", error);
            if (!ModelState.IsValid) return Page();

            Guid[] priorPhotoIds = priorPhotos.Select(x => x.Id).ToArray();
            if (await PreviewAsync(owner, prior, priorPhotoIds, photos, action, ct) is { } preview) return preview;

            return await SaveOfferAsync(owner.Id, prior, photos, priorPhotos, priorPhotoIds, now, ct);
        }
        catch (DbUpdateConcurrencyException) { return Changed(); }
        catch (Exception ex) when (ProfilePrivacy.IsStorageFailure(ex) || ex is IOException)
        {
            Response.StatusCode = 503;
            return ProblemPage("Could not confirm the save. Check your edits and retry. Reattach any missing files.");
        }
    }

    // Kept photographs stay in the owner's order and new uploads follow them. Uploads are saved as temporary
    // photographs before the page can be redisplayed, so the form refers to every photograph by id.
    private async Task<(List<ListingPhoto> Photos, List<ListingPhoto> PriorPhotos, IActionResult? Problem)> StagePhotosAsync(
        Guid ownerId, bool hasPrior, List<IFormFile> uploads, Guid[] remove, DateTimeOffset now, CancellationToken ct)
    {
        var ids = Input.PhotoIds.Except(remove).ToArray();
        if (ids.Length + uploads.Count > PhotoProcessor.Limit)
            return ([], [], ProblemPage("Use up to five photographs."));
        var candidates = !hasPrior && ids.Length == 0
            ? []
            : await db.ListingPhotos.AsNoTracking()
                .Where(p => p.OwnerId == ownerId &&
                    (p.ListingId == PublicationId || (ids.Contains(p.Id) && p.ListingId == null && p.Expires > now)))
                .Select(p => new PhotoMetadata(p.Id, p.ListingId, p.Position, p.Expires))
                .ToListAsync(ct);
        var priorPhotos = candidates.Where(p => p.ListingId == PublicationId)
            .OrderBy(p => p.Position)
            .Select(ToMetadataPhoto)
            .ToList();
        var photos = candidates.Where(p => ids.Contains(p.Id))
            .OrderBy(p => Array.IndexOf(ids, p.Id))
            .Select(ToMetadataPhoto)
            .ToList();
        if (photos.Count != ids.Length)
        {
            Input.PhotoIds = photos.Select(x => x.Id).ToArray();
            return ([], priorPhotos, ProblemPage("A photograph is no longer available. Add it again and review your changes."));
        }
        var additions = new List<ListingPhoto>();
        foreach (var upload in uploads)
        {
            if (upload.Length is <= 0 or > PhotoProcessor.MaxBytes)
                return ([], priorPhotos, ProblemPage("Each photograph must be between 1 byte and 6 MB."));
            using var stream = upload.OpenReadStream();
            var bytes = PhotoProcessor.Clean(stream);
            if (bytes == null) return ([], priorPhotos, ProblemPage("Could not read the photograph. Try a different JPEG or PNG."));
            additions.Add(new ListingPhoto { OwnerId = ownerId, Jpeg = bytes, Expires = now.AddHours(2) });
        }
        if (additions.Count != 0)
        {
            db.ListingPhotos.AddRange(additions);
            await db.SaveChangesAsync(ct);
            photos.AddRange(additions);
        }
        Input.PhotoIds = photos.Select(x => x.Id).ToArray();
        return (photos, priorPhotos, null);
    }

    private void ApplyPhotoChanges(Guid listingId, IReadOnlyList<ListingPhoto> priorPhotos, IReadOnlyList<ListingPhoto> keptPhotos)
    {
        HashSet<Guid> keptIds = keptPhotos.Select(x => x.Id).ToHashSet();
        foreach (var removed in priorPhotos.Where(p => !keptIds.Contains(p.Id)))
        {
            var tracked = db.ListingPhotos.Local.FirstOrDefault(p => p.Id == removed.Id);
            if (tracked != null)
            {
                db.ListingPhotos.Remove(tracked);
            }
            else
            {
                var stub = new ListingPhoto
                {
                    Id = removed.Id,
                    ListingId = removed.ListingId,
                    Position = removed.Position,
                    Expires = removed.Expires,
                    Jpeg = Array.Empty<byte>()
                };
                db.ListingPhotos.Attach(stub);
                db.ListingPhotos.Remove(stub);
            }
        }

        for (int i = 0; i < keptPhotos.Count; i++)
        {
            var photo = keptPhotos[i];
            var tracked = db.ListingPhotos.Local.FirstOrDefault(p => p.Id == photo.Id);
            if (tracked != null)
            {
                tracked.ListingId = listingId;
                tracked.Position = i;
                tracked.Expires = null;
            }
            else
            {
                var stub = new ListingPhoto
                {
                    Id = photo.Id,
                    ListingId = photo.ListingId,
                    Position = photo.Position,
                    Expires = photo.Expires,
                    Jpeg = Array.Empty<byte>()
                };
                var entry = db.ListingPhotos.Attach(stub);
                stub.ListingId = listingId;
                stub.Position = i;
                stub.Expires = null;
                entry.Property(x => x.ListingId).IsModified = true;
                entry.Property(x => x.Position).IsModified = true;
                entry.Property(x => x.Expires).IsModified = true;
            }
        }
    }

    private sealed record Hold(bool OnLoan, DateOnly? DueOn);

    private sealed record PhotoMetadata(Guid Id, Guid? ListingId, int Position, DateTimeOffset? Expires);

    private static ListingPhoto ToMetadataPhoto(PhotoMetadata photo) => new()
    {
        Id = photo.Id,
        ListingId = photo.ListingId,
        Position = photo.Position,
        Expires = photo.Expires,
        Jpeg = Array.Empty<byte>()
    };

    // Before handover a hold locks the whole listing. During a loan the description, photographs and pickup area
    // can change.
    private Task<Hold?> HoldAsync(Guid id, CancellationToken ct) =>
        db.Exchanges.AsNoTracking().Where(ExchangeRules.IsActive).Where(e => e.ListingId == id)
            .Select(e => new Hold(e.State == ExchangeState.OnLoan, e.DueOn)).SingleOrDefaultAsync(ct);

    private IActionResult Held()
    {
        TempData["Notice"] = "You can edit this listing when the exchange ends.";
        return RedirectToPage("Mine");
    }

    private bool Reviewed(string content)
    {
        if (string.IsNullOrEmpty(Confirmation)) return false;
        try { return _review.Unprotect(Confirmation) == content; }
        catch (CryptographicException) { return false; }
    }

    private IActionResult ProblemPage(string message)
    {
        ModelState.AddModelError("", message);
        return Page();
    }

    private IActionResult Changed()
    {
        TempData["Notice"] = "This offer was already saved, changed or expired. Check its current status.";
        return RedirectToPage("Mine");
    }

    private async Task<IActionResult> SaveOfferAsync(Guid ownerId, Listing? prior, List<ListingPhoto> photos,
        List<ListingPhoto> priorPhotos, Guid[] priorPhotoIds, DateTimeOffset now, CancellationToken ct)
    {
        if (prior?.ModerationStatus == ListingModerationStatus.SoftRemoved)
        {
            if (Input.SpoilBy < Today) return Changed();
            bool resubmitted = await _moderation.ResubmitSoftRemovedListingAsync(
                ownerId,
                prior.Id,
                Today,
                (target, _) => Input.Apply(target),
                photos.Select(x => x.Id).ToArray(),
                ct);
            if (!resubmitted) return Changed();
            TempData["Notice"] = "Listing resubmitted for Moderator review.";
            return RedirectToPage("Mine");
        }

        var offer = prior ?? new Listing { Id = PublicationId, OwnerId = ownerId, Kind = Kind };
        if (offer.Expired(Today) || Input.SpoilBy < Today) return Changed();
        var changes = prior == null ? [] : Input.MaterialChanges(prior, photos.Select(x => x.Id).ToList(), priorPhotoIds);
        if (prior == null) db.Listings.Add(offer);
        Input.Apply(offer);
        offer.Version = Guid.NewGuid();
        ApplyPhotoChanges(offer.Id, priorPhotos, photos);
        // Queued on this context, so Seekers hear about the edit only if the save below commits.
        await RequestWorkflow.QueueChangeAlertsAsync(db, offer.Id, offer.Title, changes, now, ct);
        await db.SaveChangesAsync(ct);
        TempData["Notice"] = prior == null ? "Listing published." : "Changes saved.";
        return RedirectToPage("Mine");
    }

    private async Task<IActionResult?> PreviewAsync(SharingProfile owner, Listing? prior, Guid[] priorPhotoIds,
        List<ListingPhoto> photos, string? action, CancellationToken ct)
    {
        if (prior == null || prior.ModerationStatus == ListingModerationStatus.SoftRemoved || Input.RequiresPreview(prior, priorPhotoIds))
        {
            var content = JsonSerializer.Serialize(new { owner.Id, owner.ProfileName, PublicationId, Version, Kind, Input });
            if (action != "confirm" || !Reviewed(content))
            {
                if (action == "confirm") ModelState.AddModelError("", "The offer changed. Review it again.");
                var draft = new Listing { Id = PublicationId, Kind = Kind, Owner = owner,
                    OwnerId = owner.Id, Photos = photos, Paused = prior?.Paused ?? false };
                Input.Apply(draft);
                Preview = new OfferView(draft, Today, null, null, Preview: true)
                {
                    Reputation = await reviews.SummaryForAsync(owner.Id, ct),
                    HeadingLevel = 3
                };
                Confirmation = _review.Protect(content);
                return Page();
            }
        }
        return null;
    }

    private async Task<IActionResult?> CheckPriorAsync(Listing? prior, Guid ownerId, bool editing, CancellationToken ct)
    {
        if (prior != null && prior.OwnerId != ownerId)
        {
            await audit.RecordAsync(ownerId, prior.OwnerId);
            return StatusCode(403);
        }
        if (prior == null) return editing ? Changed() : null;
        if (prior.CollectedAt != null || prior.DeletedAt != null) return NotFound();
        if (prior.ModerationStatus == ListingModerationStatus.ModerationRemoved) return StatusCode(403);
        if (await CheckHoldAsync(prior, true, ct) is { } problem) return problem;
        if (prior.ModerationStatus == ListingModerationStatus.SoftRemoved)
            SoftRemovalReason = prior.ModerationReason;
        if (!editing || prior.Kind != Kind || prior.Version != Version || prior.Expired(Today))
            return Changed();
        return null;
    }

    private Task<bool> AwaitingReviewAsync(Guid id, CancellationToken ct)
    {
        return db.ModerationCases.AnyAsync(x =>
            x.SubjectKind == ReportSubjectKind.Listing &&
            x.SubjectId == id &&
            (x.State == ModerationCaseState.Open ||
             x.State == ModerationCaseState.Escalated ||
             x.State == ModerationCaseState.PendingResubmissionReview), ct);
    }

    private async Task<IActionResult?> CheckHoldAsync(Listing offer, bool editing, CancellationToken ct)
    {
        if (await HoldAsync(offer.Id, ct) is { } hold)
        {
            if (!hold.OnLoan) return Held();
            OnLoanUntil = hold.DueOn;
            // Exchange history names the listing by its title until the return.
            if (editing && Input.Title != offer.Title) return ProblemPage("The title can't change while the item is on loan.");
        }
        return null;
    }
}
