using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using HouseFlow.Web.Api.Generated;

namespace HouseFlow.Web.Api;

/// <summary>
/// Single mapping from an error response to the front's <see cref="ApiException"/>, whichever transport produced it:
/// the generated client (it throws <see cref="GeneratedApiException"/>) or the hand-written calls of
/// <see cref="ApiService"/> (HttpResponseMessage). Carries the HTTP status and the ProblemDetails <c>code</c>
/// (see <see cref="ApiErrorCodes"/>) so pages can branch on them.
/// </summary>
public static class ApiErrorMapper
{
    /// <summary>The generated client could not (or did not want to) give an answer: same text as the hand-written path.</summary>
    private const string EmptyResponse = "Empty response";

    /// <summary>Error thrown by a generated client.</summary>
    public static ApiException FromGenerated(GeneratedApiException ex)
    {
        // A 2xx the client rejected ("Response was null which was not expected."): the API sent no usable body.
        if (ex.StatusCode is >= 200 and < 300) return new ApiException(ex.StatusCode, EmptyResponse);

        return Map(
            ex.StatusCode,
            reasonPhrase: null,
            contentType: HeaderValue(ex.Headers, "Content-Type"),
            retryAfterHeader: HeaderValue(ex.Headers, "Retry-After"),
            body: ex.Response);
    }

    /// <summary>Error response of a hand-written call.</summary>
    public static async Task<ApiException> FromResponseAsync(HttpResponseMessage resp)
    {
        string? body = null;
        if (resp.Content.Headers.ContentLength != 0 && IsJson(resp.Content.Headers.ContentType?.MediaType))
        {
            try { body = await resp.Content.ReadAsStringAsync(); }
            catch (HttpRequestException) { /* body unreadable: the status code alone still drives the UI */ }
        }

        return Map(
            (int)resp.StatusCode,
            resp.ReasonPhrase,
            resp.Content.Headers.ContentType?.MediaType,
            resp.Headers.TryGetValues("Retry-After", out var values) ? values.FirstOrDefault() : null,
            body);
    }

    /// <summary>
    /// <paramref name="reasonPhrase"/> null = unknown (the generated client does not expose it): the standard phrase of the
    /// status. The message is the server's technical text, never displayed (see <see cref="ApiException"/>).
    /// </summary>
    public static ApiException Map(int status, string? reasonPhrase, string? contentType, string? retryAfterHeader, string? body)
    {
        string message = reasonPhrase ?? DefaultMessage(status);
        string? code = null;
        double? bodyRetryAfter = null;

        if (!string.IsNullOrEmpty(body) && IsJson(contentType))
        {
            try
            {
                var parsed = JsonSerializer.Deserialize<ApiErrorBody>(body, JsonSerializerOptions.Web);
                code = string.IsNullOrWhiteSpace(parsed?.Code) ? null : parsed!.Code;
                message = FirstNonBlank(parsed?.Detail, parsed?.Error, parsed?.Message, parsed?.Title) ?? message;
                bodyRetryAfter = parsed?.RetryAfter;
            }
            catch (JsonException)
            {
                // Malformed JSON error body: the status code alone still drives the UI.
            }
        }

        return new ApiException(status, message, code, RetryAfterOf(retryAfterHeader, bodyRetryAfter));
    }

    /// <summary>
    /// <c>Retry-After</c> as a delay (seconds form or HTTP date); else the 429 body's <c>retryAfter</c>
    /// (seconds); null when neither is present.
    /// </summary>
    private static TimeSpan? RetryAfterOf(string? header, double? bodyRetryAfterSeconds)
    {
        if (header is not null && RetryConditionHeaderValue.TryParse(header, out var retryAfter))
        {
            if (retryAfter.Delta is { } delta) return delta;
            if (retryAfter.Date is { } date)
            {
                var wait = date - DateTimeOffset.UtcNow;
                return wait > TimeSpan.Zero ? wait : TimeSpan.Zero;
            }
        }
        return bodyRetryAfterSeconds is double seconds && seconds > 0 ? TimeSpan.FromSeconds(seconds) : null;
    }

    private static string DefaultMessage(int status) =>
        Enum.IsDefined(typeof(HttpStatusCode), status) ? SplitWords(((HttpStatusCode)status).ToString()) : "Request failed";

    /// <summary>« NotFound » → « Not Found ».</summary>
    private static string SplitWords(string name)
    {
        var chars = new List<char>(name.Length + 2);
        for (var i = 0; i < name.Length; i++)
        {
            if (i > 0 && char.IsUpper(name[i]) && !char.IsUpper(name[i - 1])) chars.Add(' ');
            chars.Add(name[i]);
        }
        return new string(chars.ToArray());
    }

    private static string? HeaderValue(IReadOnlyDictionary<string, IEnumerable<string>>? headers, string name) =>
        headers?.FirstOrDefault(h => string.Equals(h.Key, name, StringComparison.OrdinalIgnoreCase)).Value?.FirstOrDefault();

    private static bool IsJson(string? mediaType)
    {
        // « application/json; charset=utf-8 » as sent in a raw Content-Type header: keep the media type only.
        var type = mediaType?.Split(';')[0].Trim();
        return type is not null && (type.EndsWith("/json", StringComparison.OrdinalIgnoreCase)
            || type.EndsWith("+json", StringComparison.OrdinalIgnoreCase));
    }

    private static string? FirstNonBlank(params string?[] values) =>
        values.FirstOrDefault(v => !string.IsNullOrWhiteSpace(v));
}
