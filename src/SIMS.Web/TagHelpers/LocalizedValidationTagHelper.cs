using Microsoft.AspNetCore.Razor.TagHelpers;
using SIMS.Web.Localization;

namespace SIMS.Web.TagHelpers;

[HtmlTargetElement("input", Attributes = "asp-for")]
[HtmlTargetElement("textarea", Attributes = "asp-for")]
[HtmlTargetElement("select", Attributes = "asp-for")]
public sealed class LocalizedValidationTagHelper : TagHelper
{
    public override int Order => int.MaxValue;

    public override void Process(TagHelperContext context, TagHelperOutput output)
    {
        if (!UiText.IsVietnamese)
            return;

        foreach (var attribute in output.Attributes.Where(attribute =>
            attribute.Name.StartsWith("data-val-", StringComparison.Ordinal)
            && attribute.Name.AsSpan("data-val-".Length).IndexOf('-') < 0).ToArray())
        {
            var message = attribute.Value?.ToString();
            if (message is not null)
                output.Attributes.SetAttribute(attribute.Name, UiText.Message(message));
        }
    }
}
