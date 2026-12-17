using System.ComponentModel.DataAnnotations;

namespace MarketConnect.Domain;

public enum ReviewRole { Sharer = 0, Seeker = 1 }

// One party's review of a completed produce exchange. Private to its author until T-4 publishes it.
public sealed class SharingReview
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ExchangeId { get; set; }
    public Guid AuthorId { get; set; }
    public Guid RecipientId { get; set; }
    public ReviewRole AuthorRole { get; set; }
    public int Overall { get; set; }
    public int? Communication { get; set; }
    public int? Punctuality { get; set; }
    public int? Respect { get; set; }
    public int? Accuracy { get; set; }
    public int? Quality { get; set; }
    // The borrower's rating of a returned item. Quality applies to produce only.
    public int? ItemCondition { get; set; }
    [MaxLength(ExchangeRules.ReviewFeedbackMaxLength)] public required string Feedback { get; set; }
    public DateTimeOffset SubmittedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public DateTimeOffset? PublishedAt { get; set; }
    public DateTimeOffset? EditedAt { get; set; }
    [ConcurrencyCheck] public Guid Version { get; set; } = Guid.NewGuid();
}
