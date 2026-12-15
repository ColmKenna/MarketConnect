namespace MarketConnect.Domain;

public sealed class SharingProfile
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public required string Issuer { get; init; }
    public required string Subject { get; init; }
    public required string ProfileName { get; init; }
    public bool IsPrivate { get; set; } = true;
    public bool IsVerified { get; set; }
    public int? LocalityId { get; set; }
    public bool LocationPromptDismissed { get; set; }

    public bool CanShowToOtherMembers(ProfileField field) => field switch
    {
        ProfileField.ProfileName or ProfileField.Verification or ProfileField.ActiveListings
            or ProfileField.Reputation or ProfileField.Reviews => true,
        ProfileField.Biography or ProfileField.Photo => !IsPrivate,
        _ => false
    };
}

public enum ProfileField
{
    ProfileName, Verification, ActiveListings, Reputation, Reviews, Biography, Photo,
    FullName, Email, EmailConfirmation, Phone, ExactAddress
}
