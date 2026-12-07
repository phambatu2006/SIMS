using System.Globalization;
using System.Resources;
using System.Text.RegularExpressions;

namespace SIMS.Web.Localization;

public static class UiText
{
    private static readonly ResourceManager Resources =
        new("SIMS.Web.Localization.UiText", typeof(UiText).Assembly);

    public static string T(string? text)
    {
        if (string.IsNullOrEmpty(text) || !IsVietnamese)
            return text ?? string.Empty;

        var key = text.ToUpperInvariant();
        var translated = Resources.GetString(key, CultureInfo.CurrentUICulture);
        if (translated is null)
            return text;

        return text == key ? translated.ToUpper(CultureInfo.CurrentUICulture) : translated;
    }

    private static readonly (Regex Pattern, string Template, int FieldIndex)[] MessagePatterns =
    [
        (new(@"^The (.+) field is required\.$", RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(50)),
            "The {0} field is required.", 0),
        (new(@"^The field (.+) must be a number\.$", RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(50)),
            "The field {0} must be a number.", 0),
        (new(@"^The field (.+) must be a string with a maximum length of (\d+)\.$", RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(50)),
            "The field {0} must be a string with a maximum length of {1}.", 0),
        (new(@"^The (.+) field is not a valid e-mail address\.$", RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(50)),
            "The {0} field is not a valid e-mail address.", 0),
        (new(@"^The value '(.*)' is not valid for (.+)\.$", RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(50)),
            "The value '{0}' is not valid for {1}.", 1),
        (new(@"^The value '(.*)' is invalid\.$", RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(50)),
            "The value '{0}' is invalid.", -1),
        (new(@"^The field (.+) must be between ([\d.]+) and ([\d.]+)\.$", RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(50)),
            "The field {0} must be between {1} and {2}.", 0),
        (new(@"^Schedule conflict with ([^:]+)\. Choose another course section\.$", RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(50)),
            "Schedule conflict with {0}. Choose another course section.", -1)
    ];

    public static string Message(string message)
    {
        var translated = T(message);
        if (!IsVietnamese || translated != message || message.Length > 500)
            return translated;

        foreach (var (pattern, template, fieldIndex) in MessagePatterns)
        {
            var match = pattern.Match(message);
            if (!match.Success)
                continue;

            var values = Enumerable.Range(1, match.Groups.Count - 1).Select(index => (object?)match.Groups[index].Value).ToArray();
            if (fieldIndex >= 0)
                values[fieldIndex] = T(values[fieldIndex]?.ToString());

            return Format(template, values);
        }

        return message;
    }

    public static string Format(string template, params object?[] args) =>
        string.Format(CultureInfo.CurrentUICulture, T(template), args);

    public static bool IsVietnamese => CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "vi";

    public static string Language => IsVietnamese ? "vi" : "en";

    public static string Theme(HttpContext context) =>
        context.Request.Cookies["SIMS.Theme"] == "dark" ? "dark" : "light";

    public static CookieOptions PreferenceCookie(HttpContext context) => new()
    {
        HttpOnly = true,
        SameSite = SameSiteMode.Lax,
        Secure = context.Request.IsHttps,
        IsEssential = true,
        Path = context.Request.PathBase.HasValue ? context.Request.PathBase.Value : "/",
        MaxAge = TimeSpan.FromDays(365)
    };
}

