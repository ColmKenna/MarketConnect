namespace MarketConnect.Domain;

public sealed class ProfileWriteDenial
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public required Guid ActorProfileId { get; init; }
    public required Guid TargetProfileId { get; init; }
    public required DateTimeOffset OccurredUtc { get; init; }
    public string Action { get; init; } = "ChangeProfilePrivacy";
    public string Outcome { get; init; } = "Denied";
}
