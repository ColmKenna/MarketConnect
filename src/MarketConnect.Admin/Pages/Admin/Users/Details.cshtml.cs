using System.Security.Claims;
using MarketConnect.Admin.Pages.Shared;
using MarketConnect.Admin.Services.Users;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace MarketConnect.Admin.Pages.Admin.Users;

public class DetailsModel(IUserDetailsService userDetailsService) : PageModel
{
    private readonly IUserDetailsService _userDetailsService = userDetailsService;

    [BindProperty(SupportsGet = true)] public string Id { get; set; } = string.Empty;

    [BindProperty(SupportsGet = true)] public string Tab { get; set; } = DetailsTab.Overview;

    public UserDetailsModel Account { get; private set; } = default!;

    /// <summary>
    ///     The roles this user could still be given, in the order the service lists all
    ///     roles. Empty until the account loads.
    /// </summary>
    public IReadOnlyList<string> UnassignedRoles { get; private set; } = [];

    [BindProperty] public string? DeleteConfirmation { get; set; }

    private string? CurrentUserId => HttpContext.User.FindFirstValue(ClaimTypes.NameIdentifier)
                                     ?? HttpContext.User.FindFirstValue("sub");

    private UserId TargetUserId => UserId.Create(Id);

    private UserId? CurrentUser => CurrentUserId is { } currentUserId
        ? UserId.Create(currentUserId)
        : null;

    private UserActionContext Context => new(TargetUserId, CurrentUser);

    private bool HasUserId => !string.IsNullOrWhiteSpace(Id);

    public async Task<IActionResult> OnGetAsync(CancellationToken cancellationToken)
    {
        Tab = AdminTabState.NormalizeTab(Tab, DetailsTab.All, DetailsTab.Overview);

        if (!HasUserId)
            return NotFound();

        UserDetailsModel? user = await _userDetailsService.GetUserDetailsAsync(Context, cancellationToken);
        if (user is null)
            return NotFound();

        Account = user;
        UnassignedRoles = user.AllRoles.Except(user.AssignedRoles).ToList();
        return Page();
    }

    public async Task<IActionResult> OnPostUnlockAsync(CancellationToken cancellationToken)
    {
        if (!HasUserId)
            return NotFound();

        UserUnlockResult result = await _userDetailsService.UnlockUserAsync(Context, cancellationToken);
        if (result.Status == UserUnlockStatus.NotFound)
            return NotFound();

        if (result.Status == UserUnlockStatus.SelfActionBlocked)
        {
            TempData.SetErrorMessage(result.Errors.Count == 0
                ? "You cannot unlock your own account."
                : string.Join(" ", result.Errors));
            return RedirectToUserTab("overview");
        }

        if (result.Status == UserUnlockStatus.Failed)
        {
            TempData.SetErrorMessage(result.Errors.Count == 0
                ? "Unable to unlock the user account."
                : $"Unable to unlock the user account: {string.Join(" ", result.Errors)}");
            return RedirectToUserTab("overview");
        }

        TempData.SetStatusMessage("User account has been unlocked successfully.");
        return RedirectToUserTab("overview");
    }

    public async Task<IActionResult> OnPostAddRoleAsync(string role, CancellationToken cancellationToken)
    {
        if (!HasUserId)
            return NotFound();

        RoleChangeResult result = await _userDetailsService.AddRoleAsync(TargetUserId, role, cancellationToken);
        if (!result.Success)
        {
            if (result.ErrorMessage is "User not found." or "Role not found.")
                return NotFound();

            TempData.SetErrorMessage(result.ErrorMessage);
        }
        else
            TempData.SetStatusMessage($"Role '{role}' added.");

        return RedirectToUserTab("roles");
    }

    public async Task<IActionResult> OnPostRemoveRoleAsync(string role, CancellationToken cancellationToken)
    {
        if (!HasUserId)
            return NotFound();

        RoleChangeResult result = await _userDetailsService.RemoveRoleAsync(TargetUserId, role, cancellationToken);
        if (!result.Success)
        {
            if (result.ErrorMessage == "User not found.")
                return NotFound();

            TempData.SetErrorMessage(result.ErrorMessage);
        }
        else
            TempData.SetStatusMessage($"Role '{role}' removed.");

        return RedirectToUserTab("roles");
    }

    public async Task<IActionResult> OnPostAddClaimAsync(string claimType, string claimValue,
        CancellationToken cancellationToken)
    {
        if (!HasUserId)
            return NotFound();

        ClaimChangeResult result =
            await _userDetailsService.AddClaimAsync(TargetUserId, new UserClaim(claimType, claimValue),
                cancellationToken);
        if (!result.Success)
        {
            if (result.ErrorMessage == "User not found.")
                return NotFound();

            TempData.SetErrorMessage(result.ErrorMessage);
        }
        else
            TempData.SetStatusMessage("Claim added.");

        return RedirectToUserTab("claims");
    }

    public async Task<IActionResult> OnPostRemoveClaimAsync(string claimType, string claimValue,
        CancellationToken cancellationToken)
    {
        if (!HasUserId)
            return NotFound();

        ClaimChangeResult result = await _userDetailsService.RemoveClaimAsync(TargetUserId,
            new UserClaim(claimType, claimValue), cancellationToken);
        if (!result.Success)
        {
            if (result.ErrorMessage == "User not found.")
                return NotFound();

            TempData.SetErrorMessage(result.ErrorMessage);
        }
        else
            TempData.SetStatusMessage("Claim removed.");

        return RedirectToUserTab("claims");
    }

    public async Task<IActionResult> OnPostRevokeUserAccessAsync(CancellationToken cancellationToken)
    {
        if (!HasUserId)
            return NotFound();

        UserAccessRevokeResult result = await _userDetailsService.RevokeUserAccessAsync(Context, cancellationToken);
        if (!result.Success)
        {
            if (result.ErrorMessage == "User not found.")
                return NotFound();

            TempData.SetErrorMessage(result.ErrorMessage);
        }
        else
        {
            TempData.SetStatusMessage(result.RevokedGrantCount == 0
                ? "Access was revoked. No persisted grants were present."
                : $"Access was revoked and {result.RevokedGrantCount} persisted grant(s) were removed.");
            TempData.SetWarningMessage(result.WarningMessage);
        }

        return RedirectToUserTab("access");
    }

    public async Task<IActionResult> OnPostSuspendAsync(CancellationToken cancellationToken)
    {
        if (!HasUserId)
            return NotFound();

        UserSuspendResult result = await _userDetailsService.SuspendUserAsync(Context, cancellationToken);
        if (!result.Success)
        {
            if (result.ErrorMessage == "User not found.")
                return NotFound();
            TempData.SetErrorMessage(result.ErrorMessage);
        }
        else
            TempData.SetStatusMessage("User account has been suspended indefinitely.");

        return RedirectToUserTab("danger");
    }

    public async Task<IActionResult> OnPostDeleteAsync(CancellationToken cancellationToken)
    {
        if (!HasUserId)
            return NotFound();

        if (!string.Equals(DeleteConfirmation?.Trim(), "DELETE", StringComparison.Ordinal))
        {
            TempData.SetErrorMessage("Type DELETE exactly to confirm permanent deletion.");
            return RedirectToUserTab("danger");
        }

        UserDeleteResult result = await _userDetailsService.DeleteUserAsync(Context, cancellationToken);
        if (!result.Success)
        {
            if (result.ErrorMessage == "User not found.")
                return NotFound();
            TempData.SetErrorMessage(result.ErrorMessage);
            return RedirectToUserTab("danger");
        }

        TempData.SetStatusMessage("User account was successfully deleted.");
        return RedirectToPage("./Index");
    }

    private RedirectToPageResult RedirectToUserTab(string tab) =>
        RedirectToPage(new { id = Id, tab });

    private static class DetailsTab
    {
        public const string Overview = "overview";
        public const string Roles = "roles";
        public const string Claims = "claims";
        public const string Access = "access";
        public const string Danger = "danger";

        public static readonly string[] All = [Overview, Roles, Claims, Access, Danger];
    }
}