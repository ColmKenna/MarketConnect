using MarketConnect.ServiceDefaults.TagHelpers;
using Microsoft.AspNetCore.Html;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.Razor.TagHelpers;

namespace MarketConnect.Admin.UnitTests.TagHelpers;

public class AriaValidationTagHelperTests
{
    private sealed class SampleModel
    {
        public string Name { get; set; } = string.Empty;
    }

    private static (AriaValidationTagHelper Helper, TagHelperContext Context, TagHelperOutput Output) CreateControl(
        string tagName,
        string fieldName,
        bool hasError,
        string? existingDescribedBy = null,
        string? inputType = null)
    {
        var metadataProvider = new EmptyModelMetadataProvider();
        ModelMetadata metadata = metadataProvider.GetMetadataForProperty(typeof(SampleModel), nameof(SampleModel.Name));
        var explorer = new ModelExplorer(metadataProvider, metadata, string.Empty);
        var modelExpression = new ModelExpression(fieldName, explorer);

        var viewData = new ViewDataDictionary(metadataProvider, new ModelStateDictionary());
        var viewContext = new ViewContext { ViewData = viewData };
        if (hasError)
        {
            viewContext.ModelState.AddModelError(fieldName, "This field is required.");
        }

        var helper = new AriaValidationTagHelper
        {
            For = modelExpression,
            ViewContext = viewContext
        };

        var inputAttributes = new TagHelperAttributeList();
        var outputAttributes = new TagHelperAttributeList();
        if (inputType is not null)
        {
            inputAttributes.Add("type", inputType);
            outputAttributes.Add("type", inputType);
        }

        if (existingDescribedBy is not null)
        {
            inputAttributes.Add("aria-describedby", existingDescribedBy);
            outputAttributes.Add("aria-describedby", existingDescribedBy);
        }

        var context = new TagHelperContext(tagName, inputAttributes, new Dictionary<object, object>(), "test");
        var output = new TagHelperOutput(
            tagName,
            outputAttributes,
            (_, _) => Task.FromResult<TagHelperContent>(new DefaultTagHelperContent()));

        return (helper, context, output);
    }

    [Theory]
    [InlineData("input")]
    [InlineData("textarea")]
    [InlineData("select")]
    public void Process_WhenValid_DoesNotAddAriaInvalidOrDescribedBy(string tagName)
    {
        var (helper, context, output) = CreateControl(tagName, "Input.Name", hasError: false);

        helper.Process(context, output);

        Assert.False(output.Attributes.ContainsName("aria-invalid"));
        Assert.False(output.Attributes.ContainsName("aria-describedby"));
    }

    [Theory]
    [InlineData("input")]
    [InlineData("textarea")]
    [InlineData("select")]
    public void Process_WhenInvalid_SetsAriaInvalidAndDeterministicErrorDescribedBy(string tagName)
    {
        var (helper, context, output) = CreateControl(tagName, "Input.Name", hasError: true);

        helper.Process(context, output);

        Assert.Equal("true", output.Attributes["aria-invalid"].Value);
        Assert.Equal("Input_Name-error", output.Attributes["aria-describedby"].Value);
    }

    [Fact]
    public void Process_WhenInvalidWithExistingHelperTextDescribedBy_PreservesExistingTokensAndAppendsErrorId()
    {
        var (helper, context, output) = CreateControl(
            "input",
            "Input.ProfileName",
            hasError: true,
            existingDescribedBy: "profile-name-help");

        helper.Process(context, output);

        Assert.Equal("true", output.Attributes["aria-invalid"].Value);
        Assert.Equal("profile-name-help Input_ProfileName-error", output.Attributes["aria-describedby"].Value);
    }

    [Fact]
    public void Process_WhenInvalidWithExistingExplicitErrorId_PreservesExistingTokensWithoutDuplicating()
    {
        var (helper, context, output) = CreateControl(
            "input",
            "Input.ProfileName",
            hasError: true,
            existingDescribedBy: "profile-name-help profile-name-error");

        helper.Process(context, output);

        Assert.Equal("true", output.Attributes["aria-invalid"].Value);
        Assert.Equal("profile-name-help profile-name-error", output.Attributes["aria-describedby"].Value);
    }

    [Fact]
    public void Process_WhenInvalidWithHtmlContentDescribedBy_PreservesExistingTokens()
    {
        var (helper, context, output) = CreateControl("input", "Input.Name", hasError: true);
        output.Attributes.SetAttribute("aria-describedby", new HtmlString("name-hint"));

        helper.Process(context, output);

        Assert.Equal("true", output.Attributes["aria-invalid"].Value);
        Assert.Equal("name-hint Input_Name-error", output.Attributes["aria-describedby"].Value);
    }

    [Fact]
    public void Process_WhenHiddenInputIsInvalid_DoesNotEmitAriaAttributes()
    {
        var (helper, context, output) = CreateControl("input", "Input.Name", hasError: true, inputType: "hidden");

        helper.Process(context, output);

        Assert.False(output.Attributes.ContainsName("aria-invalid"));
        Assert.False(output.Attributes.ContainsName("aria-describedby"));
    }

    [Fact]
    public void ValidationMessageIdTagHelper_AddsDeterministicIdWhenMissing_AndPreservesExplicitId()
    {
        var metadataProvider = new EmptyModelMetadataProvider();
        ModelMetadata metadata = metadataProvider.GetMetadataForProperty(typeof(SampleModel), nameof(SampleModel.Name));
        var modelExpression = new ModelExpression("Input.Name", new ModelExplorer(metadataProvider, metadata, string.Empty));
        var viewContext = new ViewContext { ViewData = new ViewDataDictionary(metadataProvider, new ModelStateDictionary()) };

        var helper = new ValidationMessageIdTagHelper { For = modelExpression, ViewContext = viewContext };

        var withoutId = new TagHelperOutput(
            "span",
            new TagHelperAttributeList(),
            (_, _) => Task.FromResult<TagHelperContent>(new DefaultTagHelperContent()));
        helper.Process(new TagHelperContext("span", new TagHelperAttributeList(), new Dictionary<object, object>(), "a"), withoutId);
        Assert.Equal("Input_Name-error", withoutId.Attributes["id"].Value);

        var withId = new TagHelperOutput(
            "span",
            new TagHelperAttributeList { { "id", "role-name-error" } },
            (_, _) => Task.FromResult<TagHelperContent>(new DefaultTagHelperContent()));
        helper.Process(new TagHelperContext("span", new TagHelperAttributeList { { "id", "role-name-error" } }, new Dictionary<object, object>(), "b"), withId);
        Assert.Equal("role-name-error", withId.Attributes["id"].Value);
    }
}
