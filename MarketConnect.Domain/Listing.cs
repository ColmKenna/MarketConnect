using System.ComponentModel.DataAnnotations;

namespace MarketConnect.Domain;

public enum OfferKind { Item, Produce }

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
    [ConcurrencyCheck] public Guid Version { get; set; } = Guid.NewGuid();
    public List<ListingPhoto> Photos { get; set; } = [];

    public bool Expired(DateOnly today) => SpoilBy < today;
    public string Status(DateOnly today) => Expired(today) ? "Expired" : Paused ? "Unavailable" : "Available";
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
