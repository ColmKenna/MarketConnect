using MarketConnect.Admin.Pages.Shared;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace MarketConnect.Admin.Tests.Shared;

public class ModelStateExtensionsTests
{
    [Fact]
    public void AddPrefixedModelError_PrependsPrefixOnce()
    {
        var modelState = new ModelStateDictionary();

        modelState.AddPrefixedModelError("Input", "Name", "Scope name is required.");
        modelState.AddPrefixedModelError("Input", "Input.Name", "Scope name already exists.");

        Assert.True(modelState.ContainsKey("Input.Name"));
        Assert.False(modelState.ContainsKey("Name"));
        Assert.Equal(
            new[] { "Scope name is required.", "Scope name already exists." },
            modelState["Input.Name"]!.Errors.Select(error => error.ErrorMessage).ToArray());
    }

    [Fact]
    public void ClearPrefix_RemovesOnlyMatchingPrefixEntries()
    {
        var modelState = new ModelStateDictionary();
        modelState.SetModelValue("Input", "root", "root");
        modelState.SetModelValue("Input.DisplayName", "Rejected", "Rejected");
        modelState.SetModelValue("input.Description", "Rejected Desc", "Rejected Desc");
        modelState.SetModelValue("Name", "openid", "openid");
        modelState.SetModelValue("InputOther.DisplayName", "Keep", "Keep");

        modelState.ClearPrefix("Input");

        Assert.False(modelState.ContainsKey("Input"));
        Assert.False(modelState.ContainsKey("Input.DisplayName"));
        Assert.False(modelState.ContainsKey("input.Description"));
        Assert.True(modelState.ContainsKey("Name"));
        Assert.True(modelState.ContainsKey("InputOther.DisplayName"));
    }

    [Fact]
    public void IsPrefixValid_IgnoresErrorsUnderSiblingPrefixes()
    {
        var modelState = new ModelStateDictionary();
        modelState.AddModelError("Secret.Expiration", "The value 'invalid' is not valid.");

        Assert.False(modelState.IsPrefixValid("Secret"));
        Assert.True(modelState.IsPrefixValid("Basics"));
        Assert.True(modelState.IsPrefixValid("CreateScope"));
        Assert.True(modelState.IsPrefixValid("Claim"));
    }
}
