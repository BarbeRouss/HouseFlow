using System.Text.RegularExpressions;

namespace HouseFlow.Web.Localization;

/// <summary>
/// #430: target URL of a language switch. Pure (no Blazor dependency) so it can be unit-tested.
/// </summary>
public static partial class LocaleUrl
{
    // Supported locales (kept in step with Localizer.Supported). "/french" is not a prefix.
    [GeneratedRegex("^/(fr|en)(?=/|$)")]
    private static partial Regex LocalePrefix();

    /// <summary>
    /// Replaces the leading /fr or /en of <paramref name="absoluteUri"/> by <paramref name="newLocale"/>, or
    /// prepends it when the path has no prefix (the root "/", default language). The query string
    /// (?invitation=…, ?returnUrl=…) and the fragment are kept as they are.
    /// Returns a relative URL: path + query + fragment.
    /// </summary>
    public static string Switch(string absoluteUri, string newLocale)
    {
        var uri = new Uri(absoluteUri, UriKind.Absolute);
        var path = uri.AbsolutePath;
        var prefixed = LocalePrefix().IsMatch(path)
            ? LocalePrefix().Replace(path, $"/{newLocale}")
            : path == "/" ? $"/{newLocale}" : $"/{newLocale}{path}";
        return prefixed + uri.Query + uri.Fragment;
    }
}
