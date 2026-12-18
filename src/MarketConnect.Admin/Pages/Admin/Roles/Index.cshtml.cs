using MarketConnect.Admin.Configuration;
using MarketConnect.Admin.Services;
using MarketConnect.Admin.Services.Roles;
using MarketConnect.Admin.Services.Validation;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Extensions.Options;

namespace MarketConnect.Admin.Pages.Admin.Roles;

public class IndexModel : PageModel
{
    private readonly AdminConsoleOptions _options;
    private readonly IRoleService _roleService;

    public IndexModel(IRoleService roleService, IOptions<AdminConsoleOptions> options)
    {
        _roleService = roleService;
        _options = options.Value;
    }

    [BindProperty(SupportsGet = true)] public string? Filter { get; set; }

    [BindProperty(SupportsGet = true)] public int PageNumber { get; set; } = 1;

    public ListResult<RoleListItem> Roles { get; private set; } = default!;

    [TempData] public string? StatusMessage { get; set; }

    [TempData] public string? ErrorMessage { get; set; }

    public async Task OnGetAsync(CancellationToken cancellationToken)
    {
        var pagination = Pagination.From(PageNumber, _options.DefaultPageSize);
        PageNumber = pagination.PageNumber;

        Roles = await _roleService.GetRolesAsync(new ListQuery(Filter, pagination), cancellationToken);
    }

    public async Task<IActionResult> OnPostDeleteAsync(string id, CancellationToken cancellationToken)
    {
        Pagination pagination = Pagination.From(PageNumber, _options.DefaultPageSize);
        PageNumber = pagination.PageNumber;

        AdminMutationResult result = await _roleService.DeleteRoleAsync(RoleId.Create(id), cancellationToken);
        if (!result.Succeeded)
        {
            ErrorMessage = result.ErrorMessage;
            return RedirectToPage(new { Filter, PageNumber });
        }

        if (PageNumber > 1)
        {
            ListResult<RoleListItem>? remaining =
                await _roleService.GetRolesAsync(new ListQuery(Filter, pagination), cancellationToken);
            if (remaining is not null && PageNumber > remaining.TotalPages)
                PageNumber = remaining.TotalPages;
        }

        StatusMessage = "Role successfully deleted.";
        return RedirectToPage(new { Filter, PageNumber });
    }
}