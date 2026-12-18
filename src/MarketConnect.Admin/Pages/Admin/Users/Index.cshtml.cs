using System.Security.Claims;
using MarketConnect.Admin.Configuration;
using MarketConnect.Admin.Pages.Shared;
using MarketConnect.Admin.Services;
using MarketConnect.Admin.Services.Users;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Extensions.Options;

namespace MarketConnect.Admin.Pages.Admin.Users;

public class IndexModel : PageModel
{
    private readonly AdminConsoleOptions _options;
    private readonly IUserListService _userListService;

    public IndexModel(IUserListService userListService, IOptions<AdminConsoleOptions> options)
    {
        _userListService = userListService;
        _options = options.Value;
    }

    [BindProperty(SupportsGet = true)] public string? Filter { get; set; }

    [BindProperty(SupportsGet = true)] public int PageNumber { get; set; } = 1;

    public ListResult<UserListItem> Users { get; private set; } = default!;

    private string? CurrentUserId => HttpContext?.User?.FindFirstValue(ClaimTypes.NameIdentifier)
                                     ?? HttpContext?.User?.FindFirstValue("sub");

    private UserId? CurrentUser => CurrentUserId is { } currentUserId
        ? UserId.Create(currentUserId)
        : null;

    public async Task OnGetAsync(CancellationToken cancellationToken)
    {
        var pagination = Pagination.From(PageNumber, _options.DefaultPageSize);
        PageNumber = pagination.PageNumber;

        Users = await _userListService.GetUsersAsync(new ListQuery(Filter, pagination), cancellationToken);
    }

    public async Task<IActionResult> OnPostUnlockAsync(string id, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(id))
            return NotFound();

        PageNumber = Pagination.From(PageNumber, _options.DefaultPageSize).PageNumber;

        UserUnlockResult result =
            await _userListService.UnlockUserAsync(new UserActionContext(UserId.Create(id), CurrentUser),
                cancellationToken);
        if (result.Status == UserUnlockStatus.NotFound)
            return NotFound();

        if (result.Status == UserUnlockStatus.SelfActionBlocked)
        {
            TempData.SetErrorMessage(result.Errors.Count == 0
                ? "You cannot unlock your own account."
                : string.Join(" ", result.Errors));
            return RedirectToPage(new { Filter, PageNumber });
        }

        if (result.Status == UserUnlockStatus.Failed)
        {
            TempData.SetErrorMessage(result.Errors.Count == 0
                ? "Unable to unlock the user account."
                : $"Unable to unlock the user account: {string.Join(" ", result.Errors)}");
            return RedirectToPage(new { Filter, PageNumber });
        }

        TempData.SetStatusMessage("User account has been unlocked successfully.");
        return RedirectToPage(new { Filter, PageNumber });
    }
}