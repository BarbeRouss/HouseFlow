using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Extensions.FileProviders;

/// <summary>
/// Security headers of the frontend (#537). The single source of the values is the <c>globalHeaders</c> of
/// <c>staticwebapp.config.json</c>, which the Azure Static Web App applies itself; this host applies the very same list,
/// so CI, previews and local development exercise the policy that production sends. Two tokens are resolved here, as
/// <c>scripts/ci/write-runtime-config.sh</c> does at deployment: <c>{API_ORIGIN}</c> (per request, see
/// <see cref="Apply"/>) and <c>{IMPORTMAP_HASH}</c> (hash of the inline import map of the served index.html).
/// </summary>
internal sealed partial class SecurityHeaders
{
    public const string ConfigFile = "staticwebapp.config.json";

    private const string ApiOriginToken = "{API_ORIGIN}";
    private const string ImportMapHashToken = "{IMPORTMAP_HASH}";

    // Same rule as the deployment script: the exact bytes between the tags, hashed as the browser does for a CSP.
    [GeneratedRegex("<script type=\"importmap\">(.*?)</script>", RegexOptions.Singleline)]
    private static partial Regex ImportMapRegex();

    private readonly (string Name, string Template)[] _headers;

    private SecurityHeaders((string, string)[] headers) => _headers = headers;

    public static SecurityHeaders Load(IFileProvider webRoot)
    {
        var index = ReadFile(webRoot, "index.html");
        var importMap = ImportMapRegex().Match(Encoding.UTF8.GetString(index));
        if (!importMap.Success)
            throw new InvalidOperationException("index.html has no inline <script type=\"importmap\">: cannot compute the script-src hash.");
        var hash = "'sha256-" + Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(importMap.Groups[1].Value))) + "'";

        using var config = JsonDocument.Parse(ReadFile(webRoot, ConfigFile));
        if (!config.RootElement.TryGetProperty("globalHeaders", out var globalHeaders))
            throw new InvalidOperationException($"{ConfigFile} has no globalHeaders.");
        var headers = globalHeaders.EnumerateObject()
            .Select(h => (h.Name, h.Value.GetString()!.Replace(ImportMapHashToken, hash)))
            .ToArray();
        return new SecurityHeaders(headers);
    }

    /// <summary>Sets every header on the response; <paramref name="apiBaseUrl"/> is the API address resolved for this request.</summary>
    public void Apply(HttpResponse response, string apiBaseUrl)
    {
        var apiOrigin = Uri.TryCreate(apiBaseUrl, UriKind.Absolute, out var uri) ? uri.GetLeftPart(UriPartial.Authority) : "";
        foreach (var (name, template) in _headers)
            response.Headers[name] = template.Replace(ApiOriginToken, apiOrigin);
    }

    private static byte[] ReadFile(IFileProvider webRoot, string path)
    {
        var file = webRoot.GetFileInfo(path);
        if (!file.Exists)
            throw new InvalidOperationException($"{path} not found in the web root of the host.");
        using var stream = file.CreateReadStream();
        using var buffer = new MemoryStream();
        stream.CopyTo(buffer);
        return buffer.ToArray();
    }
}
