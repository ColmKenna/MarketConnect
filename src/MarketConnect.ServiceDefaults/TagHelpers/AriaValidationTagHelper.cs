using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Html;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.Razor.TagHelpers;

namespace MarketConnect.ServiceDefaults.TagHelpers;

/// <summary>
///     Automatically emits <c>aria-invalid="true"</c> and links <c>aria-describedby</c> to a
///     deterministic validation message span ID whenever a bound <c>asp-for</c> control has
///     server-side <see cref="ModelStateDictionary"/> errors.
/// </summary>
[HtmlTargetElement("input", Attributes = "asp-for")]
[HtmlTargetElement("textarea", Attributes = "asp-for")]
[HtmlTargetElement("select", Attributes = "asp-for")]
public sealed class AriaValidationTagHelper : TagHelper
{
    public override int Order => 1000;

    [HtmlAttributeName("asp-for")]
    public ModelExpression? For { get; set; }

    [HtmlAttributeNotBound]
    [ViewContext]
    public ViewContext ViewContext { get; set; } = null!;

    public static string GetErrorId(string fullHtmlFieldName) =>
        $"{TagBuilder.CreateSanitizedId(fullHtmlFieldName, "_")}-error";

    public override void Process(TagHelperContext context, TagHelperOutput output)
    {
        if (For is null || ViewContext is null)
        {
            return;
        }

        if (output.Attributes.TryGetAttribute("type", out TagHelperAttribute? typeAttribute) &&
            string.Equals(GetAttributeValue(typeAttribute), "hidden", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        string fullName = ViewContext.ViewData.TemplateInfo.GetFullHtmlFieldName(For.Name);
        if (string.IsNullOrEmpty(fullName))
        {
            return;
        }

        if (!ViewContext.ModelState.TryGetValue(fullName, out ModelStateEntry? entry) ||
            entry.Errors.Count == 0)
        {
            return;
        }

        output.Attributes.SetAttribute("aria-invalid", "true");

        string errorId = GetErrorId(fullName);
        List<string> tokens = [];

        if (output.Attributes.TryGetAttribute("aria-describedby", out TagHelperAttribute? describedByAttribute))
        {
            string existing = GetAttributeValue(describedByAttribute);
            if (!string.IsNullOrWhiteSpace(existing))
            {
                tokens.AddRange(existing.Split(' ', StringSplitOptions.RemoveEmptyEntries));
            }
        }

        bool hasErrorReference = tokens.Any(token =>
            string.Equals(token, errorId, StringComparison.Ordinal) ||
            token.EndsWith("-error", StringComparison.OrdinalIgnoreCase));

        if (!hasErrorReference)
        {
            tokens.Add(errorId);
        }

        if (tokens.Count > 0)
        {
            output.Attributes.SetAttribute("aria-describedby", string.Join(" ", tokens));
        }
    }

    private static string GetAttributeValue(TagHelperAttribute attribute)
    {
        if (attribute.Value is string text)
        {
            return text;
        }

        if (attribute.Value is IHtmlContent content)
        {
            using var writer = new StringWriter();
            content.WriteTo(writer, HtmlEncoder.Default);
            return writer.ToString();
        }

        return attribute.Value?.ToString() ?? string.Empty;
    }
}

/// <summary>
///     Ensures <c>span[asp-validation-for]</c> elements carry a deterministic <c>id</c> matching
///     <see cref="AriaValidationTagHelper.GetErrorId"/> when an explicit <c>id</c> is not provided.
/// </summary>
[HtmlTargetElement("span", Attributes = "asp-validation-for")]
public sealed class ValidationMessageIdTagHelper : TagHelper
{
    public override int Order => 1000;

    [HtmlAttributeName("asp-validation-for")]
    public ModelExpression? For { get; set; }

    [HtmlAttributeNotBound]
    [ViewContext]
    public ViewContext ViewContext { get; set; } = null!;

    public override void Process(TagHelperContext context, TagHelperOutput output)
    {
        if (For is null || ViewContext is null || output.Attributes.ContainsName("id"))
        {
            return;
        }

        string fullName = ViewContext.ViewData.TemplateInfo.GetFullHtmlFieldName(For.Name);
        if (string.IsNullOrEmpty(fullName))
        {
            return;
        }

        output.Attributes.SetAttribute("id", AriaValidationTagHelper.GetErrorId(fullName));
    }
}

/// <summary>
///     Suppresses <c>div[asp-validation-summary]</c> elements when <see cref="ModelStateDictionary"/>
///     contains no errors matching the configured <see cref="ValidationSummary"/> mode, preventing
///     empty <c>role="alert"</c> containers from being rendered.
/// </summary>
[HtmlTargetElement("div", Attributes = "asp-validation-summary")]
public sealed class ValidationSummaryGuardTagHelper : TagHelper
{
    public override int Order => 1000;

    [HtmlAttributeName("asp-validation-summary")]
    public ValidationSummary ValidationSummary { get; set; }

    [HtmlAttributeNotBound]
    [ViewContext]
    public ViewContext ViewContext { get; set; } = null!;

    public override void Process(TagHelperContext context, TagHelperOutput output)
    {
        if (ViewContext is null)
        {
            return;
        }

        bool hasErrors = ValidationSummary switch
        {
            ValidationSummary.None => false,
            ValidationSummary.ModelOnly =>
                ViewContext.ModelState.TryGetValue(string.Empty, out ModelStateEntry? entry) &&
                entry.Errors.Count > 0,
            ValidationSummary.All => !ViewContext.ModelState.IsValid,
            _ => false
        };

        if (!hasErrors)
        {
            output.SuppressOutput();
        }
    }
}
