using System.Security.Claims;

namespace MarketConnect.App.Tests;

[Trait("Story", "US-0056")]
public class MemberAuthenticationTests
{
    [Theory, Trait("AC", "AC-9")]
    [InlineData("false", "true", false)]
    [InlineData("true", "false", false)]
    [InlineData("true", "true", true)]
    public void RequiresConfirmedMembership(string member, string confirmed, bool expected)
    {
        var principal = new ClaimsPrincipal(new ClaimsIdentity(new[]
        {
            new Claim("member", member), new Claim("email_verified", confirmed), new Claim("sub", "123")
        }, "test"));
        Assert.Equal(expected, MemberAuthentication.IsMember(principal));
    }
}
