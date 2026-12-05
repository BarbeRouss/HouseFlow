using CookieHeaderValue = Microsoft.Net.Http.Headers.CookieHeaderValue;

namespace HouseFlow.API.Authentication;

/// <summary>
/// Forme unique du cookie de refresh. Un navigateur n'honore une suppression que si les
/// attributs (nom, chemin, SameSite, Secure) correspondent au cookie qu'il a stocké, et
/// plusieurs contrôleurs le posent ou l'effacent (authentification, suppression de compte) :
/// la connaissance de ces attributs vit donc ici, à un seul endroit.
/// </summary>
public static class RefreshTokenCookie
{
    /// <summary>Nom du cookie HttpOnly portant le jeton de rafraîchissement.</summary>
    public const string Name = "refreshToken";

    /// <summary>
    /// Portée du cookie : il n'est envoyé qu'aux endpoints d'authentification qui en ont
    /// besoin, et non à toute l'API (minimisation, RGPD Art. 25 et 32).
    /// </summary>
    public const string CookiePath = "/api/v1/auth";

    /// <summary>
    /// Chemin du cookie avant le 11/09/2026 (b4d34f8) : un navigateur qui l'a gardé en possède deux,
    /// <c>refreshToken</c> (chemin <c>/</c>) et <c>refreshToken</c> (chemin <see cref="CookiePath"/>),
    /// tous deux renvoyés à l'API. Aucune suppression ne visait l'ancien chemin (#381).
    /// </summary>
    public const string LegacyCookiePath = "/";

    /// <summary>
    /// « Lax » (défaut) protège /auth/refresh et /auth/logout contre le CSRF. « None » n'est
    /// destiné qu'aux déploiements où le frontend et l'API vivent sur des sites différents
    /// (previews de PR : Static Web App + Container App), où un cookie Lax ne serait ni
    /// stocké ni renvoyé.
    /// </summary>
    public static SameSiteMode ResolveSameSite(IConfiguration configuration) =>
        Enum.TryParse<SameSiteMode>(configuration["Auth:CookieSameSite"], ignoreCase: true, out var mode)
            ? mode
            : SameSiteMode.Lax;

    /// <param name="expires">
    /// Expiration d'un cookie persistant (« se souvenir de moi ») ; null pour un cookie de
    /// session, que le navigateur oublie à sa fermeture.
    /// </param>
    public static CookieOptions Options(HttpRequest request, SameSiteMode sameSite, DateTime? expires) => new()
    {
        HttpOnly = true, // inaccessible au JavaScript (protection XSS)
        // Toujours Secure hors Development : ne dépend pas de la détection du schéma derrière le
        // reverse proxy (tant que l'ingress n'était pas un proxy de confiance, IsHttps valait false
        // en production et le jeton de 365 jours partait en clair sur une navigation http:// forcée
        // avant la redirection 301). Les navigateurs exigent aussi Secure avec SameSite=None ; les
        // hôtes loopback l'acceptent en HTTP simple (E2E locale et CI).
        Secure = RequiresSecure(request, sameSite),
        SameSite = sameSite,
        Expires = expires,
        Path = CookiePath,
        IsEssential = true // cookie strictement nécessaire — exempté de consentement (art. 82 loi Informatique et Libertés)
    };

    /// <summary>
    /// Règle <c>Secure</c> des cookies d'authentification de l'API (celui-ci et <c>oauthSession</c>) :
    /// toujours hors Development, et partout avec SameSite=None ou sur une requête HTTPS.
    /// </summary>
    public static bool RequiresSecure(HttpRequest request, SameSiteMode sameSite) =>
        request.IsHttps || sameSite == SameSiteMode.None || !IsDevelopment(request.HttpContext);

    private static bool IsDevelopment(HttpContext context) =>
        context.RequestServices?.GetService<IHostEnvironment>()?.IsDevelopment() ?? false;

    public static void Append(HttpResponse response, string refreshToken, SameSiteMode sameSite, DateTime? expires)
    {
        ClearLegacyIfPresent(response, sameSite);
        response.Cookies.Append(Name, refreshToken, Options(response.HttpContext.Request, sameSite, expires));
    }

    /// <summary>Efface le cookie avec les mêmes attributs que lors de sa pose, sans quoi le navigateur le conserve.</summary>
    public static void Clear(HttpResponse response, SameSiteMode sameSite)
    {
        ClearLegacyIfPresent(response, sameSite);
        response.Cookies.Delete(Name, Options(response.HttpContext.Request, sameSite, expires: null));
    }

    /// <summary>
    /// Toutes les valeurs de <c>refreshToken</c> envoyées par le navigateur, dans l'ordre de l'en-tête
    /// <c>Cookie</c> (le chemin le plus précis d'abord, RFC 6265 §5.4). <c>Request.Cookies</c> n'en
    /// expose qu'une seule : avec deux cookies de même nom, on ne voyait pas l'autre.
    /// </summary>
    public static IReadOnlyList<string> ReadAll(HttpRequest request)
    {
        var values = new List<string>();
        if (!CookieHeaderValue.TryParseList(request.Headers.Cookie, out var cookies)) return values;
        foreach (var cookie in cookies)
        {
            if (!cookie.Name.Equals(Name, StringComparison.Ordinal) || !cookie.Value.HasValue) continue;
            var value = Uri.UnescapeDataString(cookie.Value.Value);
            if (value.Length > 0 && !values.Contains(value)) values.Add(value);
        }
        return values;
    }

    /// <summary>
    /// Le navigateur a envoyé plus d'un <c>refreshToken</c> : l'un d'eux porte l'ancien chemin. On le
    /// supprime sur sa portée d'origine ; hors de ce cas, aucun en-tête supplémentaire n'est émis.
    /// </summary>
    public static void ClearLegacyIfPresent(HttpResponse response, SameSiteMode sameSite)
    {
        var request = response.HttpContext.Request;
        if (ReadAll(request).Count < 2) return;
        var options = Options(request, sameSite, expires: null);
        options.Path = LegacyCookiePath;
        response.Cookies.Delete(Name, options);
    }
}
