using MarketConnect.Admin.Pages.Admin;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace MarketConnect.Admin.Tests.Pages.Admin;

public class ModelStateExtensionsTests
{
    [Fact]
    public void AddValidationErrors_WithoutPrefix_PreservesRawKeysAndOrder()
    {
        var modelState = new ModelStateDictionary();
        var errors = new Dictionary<string, string[]>
        {
            [string.Empty] = ["General failure."],
            ["ClientName"] = ["Client name is required."],
            ["Input.RedirectUris"] = ["Redirect URI is invalid."]
        };

        modelState.AddValidationErrors(errors);

        Assert.Equal([string.Empty, "ClientName", "Input.RedirectUris"], modelState.Keys.ToArray());
        Assert.Equal(["General failure."], modelState[string.Empty]!.Errors.Select(e => e.ErrorMessage));
        Assert.Equal(["Client name is required."], modelState["ClientName"]!.Errors.Select(e => e.ErrorMessage));
        Assert.Equal(["Redirect URI is invalid."], modelState["Input.RedirectUris"]!.Errors.Select(e => e.ErrorMessage));
    }

    [Fact]
    public void AddValidationErrors_WithEmptyPrefix_PreservesRawKeys()
    {
        var modelState = new ModelStateDictionary();
        var errors = new Dictionary<string, string[]>
        {
            ["ClientId"] = ["Client ID is required."],
            [string.Empty] = ["General error."]
        };

        modelState.AddValidationErrors(errors, string.Empty);

        Assert.Equal(2, modelState.Count);
        Assert.Equal(["Client ID is required."], modelState["ClientId"]!.Errors.Select(e => e.ErrorMessage));
        Assert.Equal(["General error."], modelState[string.Empty]!.Errors.Select(e => e.ErrorMessage));
    }

    [Fact]
    public void AddValidationErrors_WithPrefix_PrependsPrefixToUnprefixedKeys()
    {
        var modelState = new ModelStateDictionary();
        var errors = new Dictionary<string, string[]>
        {
            ["ClientId"] = ["A client with this ID already exists."],
            ["ClientName"] = ["Client Name is required."]
        };

        modelState.AddValidationErrors(errors, "Input.");

        Assert.Equal(["Input.ClientId", "Input.ClientName"], modelState.Keys.ToArray());
        Assert.Equal(["A client with this ID already exists."],
            modelState["Input.ClientId"]!.Errors.Select(e => e.ErrorMessage));
        Assert.Equal(["Client Name is required."],
            modelState["Input.ClientName"]!.Errors.Select(e => e.ErrorMessage));
    }

    [Fact]
    public void AddValidationErrors_WithPrefix_LeavesAlreadyPrefixedKeysUnchangedUsingOrdinalComparison()
    {
        var modelState = new ModelStateDictionary();
        var errors = new Dictionary<string, string[]>
        {
            ["Input.ClientId"] = ["Already prefixed."],
            ["input.ClientId"] = ["Different casing."]
        };

        modelState.AddValidationErrors(errors, "Input.");

        Assert.Equal(["Input.ClientId", "Input.input.ClientId"], modelState.Keys.ToArray());
        Assert.Equal(["Already prefixed."], modelState["Input.ClientId"]!.Errors.Select(e => e.ErrorMessage));
        Assert.Equal(["Different casing."], modelState["Input.input.ClientId"]!.Errors.Select(e => e.ErrorMessage));
    }

    [Fact]
    public void AddValidationErrors_WithPrefix_LeavesEmptyKeyUnchanged()
    {
        var modelState = new ModelStateDictionary();
        var errors = new Dictionary<string, string[]>
        {
            [string.Empty] = ["Summary error."],
            ["ClientId"] = ["Field error."]
        };

        modelState.AddValidationErrors(errors, "Input.");

        Assert.Equal([string.Empty, "Input.ClientId"], modelState.Keys.ToArray());
        Assert.Equal(["Summary error."], modelState[string.Empty]!.Errors.Select(e => e.ErrorMessage));
        Assert.Equal(["Field error."], modelState["Input.ClientId"]!.Errors.Select(e => e.ErrorMessage));
    }

    [Fact]
    public void AddValidationErrors_MultipleMessagesPerKey_PreservesMessageOrder()
    {
        var modelState = new ModelStateDictionary();
        var errors = new Dictionary<string, string[]>
        {
            ["Secret.Description"] = ["First error.", "Second error.", "Third error."],
            ["Secret.Expiration"] = ["Expiration must be in the future."]
        };

        modelState.AddValidationErrors(errors);

        Assert.Equal(
            ["First error.", "Second error.", "Third error."],
            modelState["Secret.Description"]!.Errors.Select(e => e.ErrorMessage));
        Assert.Equal(
            ["Expiration must be in the future."],
            modelState["Secret.Expiration"]!.Errors.Select(e => e.ErrorMessage));
    }

    [Fact]
    public void AddValidationErrors_EmptyDictionary_LeavesModelStateEmptyAndValid()
    {
        var modelState = new ModelStateDictionary();
        var errors = new Dictionary<string, string[]>();

        modelState.AddValidationErrors(errors, "Input.");

        Assert.True(modelState.IsValid);
        Assert.Empty(modelState);
    }
}
