using Microsoft.AspNetCore.Identity;

namespace MarketConnect.Admin.Services.Users;

public enum UserUnlockStatus
{
    Succeeded,
    NotFound,
    SelfActionBlocked,
    Failed
}

public sealed record UserUnlockResult(UserUnlockStatus Status, IReadOnlyList<string> Errors)
{
    public static UserUnlockResult Succeeded { get; } = new(UserUnlockStatus.Succeeded, Array.Empty<string>());

    public static UserUnlockResult NotFound { get; } = new(UserUnlockStatus.NotFound, Array.Empty<string>());

    public static UserUnlockResult SelfActionBlocked { get; } = new(
        UserUnlockStatus.SelfActionBlocked,
        new[] { "You cannot unlock your own account." });

    public static UserUnlockResult Failed(IdentityResult result) => new(
        UserUnlockStatus.Failed,
        result.Errors
            .Select(error => error.Description)
            .Where(description => !string.IsNullOrWhiteSpace(description))
            .ToArray());
}