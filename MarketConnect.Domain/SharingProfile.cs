namespace MarketConnect.Domain;

public sealed class SharingProfile
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public required string Issuer { get; init; }
    public required string Subject { get; init; }
    public required string ProfileName { get; init; }
    public bool IsPrivate { get; set; } = true;
    public bool IsVerified { get; set; }
}
