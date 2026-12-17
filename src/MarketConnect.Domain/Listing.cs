using System.ComponentModel.DataAnnotations;

namespace MarketConnect.Domain;

public enum OfferKind { Item, Produce }

public enum ListingModerationStatus { None, SoftRemoved, ModerationRemoved }

public sealed class Listing
{
    public Guid Id { get; set; }
    public Guid OwnerId { get; set; }
    public SharingProfile Owner { get; set; } = null!;
    public OfferKind Kind { get; set; }
    [MaxLength(100)] public string Title { get; set; } = "";
    [MaxLength(2000)] public string Description { get; set; } = "";
    public int PickupId { get; set; }
    public decimal? Quantity { get; set; }
    [MaxLength(24)] public string? Unit { get; set; }
    public DateOnly? SpoilBy { get; set; }
    public bool Paused { get; set; }
    // Permanent closure of a produce listing, independent of temporary pauses and moderation.
    public DateTimeOffset? CollectedAt { get; set; }
    // The Sharer deleted the listing. Kept as a row so exchange and request history still name it.
    public DateTimeOffset? DeletedAt { get; set; }
    public ListingModerationStatus ModerationStatus { get; set; }
    [MaxLength(500)] public string? ModerationReason { get; set; }
    public bool SuspensionHidden { get; set; }
    [ConcurrencyCheck] public Guid Version { get; set; } = Guid.NewGuid();
    public List<ListingPhoto> Photos { get; set; } = [];

    public bool Expired(DateOnly today) => SpoilBy < today;
    public bool IsPubliclyVisible(DateOnly today) =>
        CollectedAt == null && DeletedAt == null && !Expired(today) && !Paused && ModerationStatus == ListingModerationStatus.None && !SuspensionHidden;
    public string Status(DateOnly today) =>
        CollectedAt != null ? "Collected" :
        DeletedAt != null ? "Deleted" :
        ModerationStatus == ListingModerationStatus.ModerationRemoved ? "Removed" :
        ModerationStatus == ListingModerationStatus.SoftRemoved ? "Needs revision" :
        SuspensionHidden ? "Hidden" :
        Expired(today) ? "Expired" : Paused ? "Unavailable" : "Available";
}

public sealed class ListingPhoto
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public Guid OwnerId { get; init; }
    public Guid? ListingId { get; set; }
    public Listing? Listing { get; set; }
    public DateTimeOffset? Expires { get; set; }
    public int Position { get; set; }
    public required byte[] Jpeg { get; init; }
}
