namespace MarketConnect.Admin.Data;

public enum RegistrationMailKind
{
    Confirmation,
    ConfirmationReminder,
    AccountRecovery,
    StaffAccountRecovery
}

public sealed class RegistrationMail
{
    public Guid Id { get; init; }
    public required string Recipient { get; init; }
    public RegistrationMailKind Kind { get; init; }
    public DateTimeOffset NextAttemptUtc { get; set; }
    public DateTimeOffset? DeliveredUtc { get; set; }
}
