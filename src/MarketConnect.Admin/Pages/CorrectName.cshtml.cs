using System.Diagnostics.CodeAnalysis;
using MarketConnect.Admin.Data;
using MarketConnect.Admin.Registration;
using MarketConnect.Data;
using MarketConnect.Domain;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace MarketConnect.Admin.Pages;

[Authorize, RequiresSharingSchema, ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class CorrectNameModel(SignInManager<ApplicationUser> signIn, MemberAccess access,
    ApplicationDbContext identity, MarketConnectDbContext sharing, VerificationWorkflow workflow,
    IConfiguration config) : PageModel
{
    public string ReturnLink => config["Clients:MemberUri"]?.TrimEnd('/') + "/Verification";
    public bool Support { get; private set; }
    public string? Registered { get; private set; }

    private async Task<(ApplicationUser User, SharingProfile Profile)?> ResolveAsync()
    {
        if (await signIn.UserManager.GetUserAsync(User) is not
            { RegistrationConsentUtc: not null, EmailConfirmed: true, SessionVersion: { } version } user ||
            User.FindFirst(MemberClient.SessionVersionClaim)?.Value != version.ToString("N")) return null;
        var issuer = config["Registration:Authority"]?.TrimEnd('/');
        var p = await sharing.Profiles.AsNoTracking().SingleOrDefaultAsync(x => x.Issuer == issuer && x.Subject == user.Id);
        if (p == null) return null;
        Support = p.IsVerified || p.IdentityApproved != null || p.AddressApproved != null;
        Registered = user.FullName;
        return (user, p);
    }

    public async Task<IActionResult> OnGetAsync() => await ResolveAsync() == null ? StatusCode(403) : Page();

    public async Task<IActionResult> OnPostAsync(string? fullName, string? password, CancellationToken ct)
    {
        if (await ResolveAsync() is not { } account) return StatusCode(403);
        if (Support) return Page();
        var user = account.User;
        fullName = fullName?.Trim();
        if (!IsNewName(fullName, user.FullName) || string.IsNullOrEmpty(password))
        {
            ModelState.AddModelError("", "Enter a different full name and your current password.");
            return Page();
        }
        var proof = await access.CheckSignInAsync(user.Email!, password, ct);
        if (!ProvesCurrentSession(proof, user))
        {
            ModelState.AddModelError("", "Could not confirm your password. Try again or sign in again.");
            return Page();
        }

        // Aspire provisions both catalogs on one SQL instance. Enlist the Identity update
        // in the same local transaction as the withdrawals. Never forward the password.
        var catalog = identity.Database.GetDbConnection().Database.Replace("]", "]]");
        if (identity.Database.GetDbConnection().DataSource != sharing.Database.GetDbConnection().DataSource)
            return StatusCode(503);
        var saved = await workflow.CorrectName(account.Profile.Id, () =>
            UpdateIdentityNameAsync(catalog, user.Id, proof.SessionVersion!.Value, fullName, ct));
        if (!saved) return StatusCode(409);
        await signIn.SignOutAsync();
        return Redirect(ReturnLink);
    }

    private static bool IsNewName([NotNullWhen(true)] string? fullName, string? registeredName) =>
        !string.IsNullOrEmpty(fullName) && fullName.Length <= 100 && !fullName.Any(char.IsControl) &&
        fullName != registeredName;

    // The password must belong to this account and to the session the member is signed in with.
    private static bool ProvesCurrentSession(PasswordCheck proof, ApplicationUser user) =>
        proof.Result == PasswordResult.Accepted && proof.SubjectId == user.Id &&
        proof.SessionVersion == user.SessionVersion;

    // Runs inside the sharing transaction that CorrectName opens. The update only applies while the member's
    // session version still matches, so a concurrent sign-out or rotation makes it affect no rows.
    private async Task<bool> UpdateIdentityNameAsync(string catalog, string userId, Guid sessionVersion,
        string fullName, CancellationToken ct)
    {
        await using var cmd = sharing.Database.GetDbConnection().CreateCommand();
        cmd.Transaction = sharing.Database.CurrentTransaction!.GetDbTransaction();
        cmd.CommandText = $"""
            UPDATE [{catalog}].dbo.AspNetUsers
            SET FullName=@name, SessionVersion=NEWID(), SecurityStamp=CONVERT(nvarchar(36),NEWID()),
                ConcurrencyStamp=CONVERT(nvarchar(36),NEWID())
            WHERE Id=@id AND SessionVersion=@version AND EmailConfirmed=1 AND RegistrationConsentUtc IS NOT NULL
            """;
        foreach (var (key, value) in new Dictionary<string, object>
                 { ["@id"] = userId, ["@version"] = sessionVersion, ["@name"] = fullName })
        {
            var parameter = cmd.CreateParameter();
            parameter.ParameterName = key;
            parameter.Value = value;
            cmd.Parameters.Add(parameter);
        }
        return await cmd.ExecuteNonQueryAsync(ct) == 1;
    }
}
