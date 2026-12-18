using MarketConnect.Data;
using MarketConnect.Domain;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace MarketConnect.App.UnitTests;

public sealed class ModelStateFieldErrorsTests
{
    [Fact]
    public void AddFieldErrors_PrefixesFieldKeysAndRoutesBlankFieldToModelLevel()
    {
        var modelState = new ModelStateDictionary();
        modelState.AddFieldErrors(
            [
                new FieldError("Title", "Remove contact details."),
                new FieldError("", "Add at least one item photograph.")
            ],
            "Input.");

        Assert.Equal(["Remove contact details."], modelState["Input.Title"]!.Errors.Select(e => e.ErrorMessage).ToArray());
        Assert.Equal(["Add at least one item photograph."], modelState[""]!.Errors.Select(e => e.ErrorMessage).ToArray());
    }

    [Fact]
    public void AddFieldErrors_ReplacesBindingErrorOnceAndKeepsMultipleDomainErrors()
    {
        var modelState = new ModelStateDictionary();
        modelState.SetModelValue("Purpose", "a@b.c", "a@b.c");
        modelState.AddModelError("Purpose", "Low-level binding error.");

        modelState.AddFieldErrors(
        [
            new FieldError("Purpose", "Too short."),
            new FieldError("Purpose", "No contact details.")
        ]);

        var entry = modelState["Purpose"]!;
        Assert.Equal("a@b.c", entry.AttemptedValue);
        Assert.Equal(["Too short.", "No contact details."], entry.Errors.Select(e => e.ErrorMessage).ToArray());
    }

    [Fact]
    public void OfferEditor_FieldErrors_MapsEachInvalidFieldAndPreservesDistinctErrors()
    {
        var today = new DateOnly(2026, 6, 1);
        var editor = new OfferEditor
        {
            Title = "Call 0871234567",
            Description = "Email me at test@example.com",
            Pickup = "Unknown Place",
            Quantity = -1,
            Unit = "stones",
            SpoilBy = today.AddDays(-1)
        };

        var fieldErrors = editor.FieldErrors(OfferKind.Produce, today).ToList();
        Assert.Equal(
            ["Title", "Description", "Pickup", "Unit", "Quantity", "SpoilBy"],
            fieldErrors.Select(e => e.Field).ToArray());

        var legacyErrors = editor.Errors(OfferKind.Produce, today).ToList();
        Assert.Equal(5, legacyErrors.Count);
    }
}
