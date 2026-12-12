using System.Text.RegularExpressions;
using Serilog.Core;
using Serilog.Events;
using Serilog.Parsing;

namespace HouseFlow.API.Logging;

/// <summary>
/// Last line of defence before a log event leaves for PostHog (issue #450). The rule stays "never log personal data"
/// (CLAUDE.md); this wrapper only catches what slips through, on the export branch only — the console keeps everything.
/// <list type="bullet">
/// <item>Properties whose name says they hold personal data or a secret (<c>Email</c>, <c>IpAddress</c>, <c>RefreshToken</c>,
/// <c>Password</c>…) are removed. A removed property still named in the message template renders as <c>{Name}</c>, so
/// nothing leaks through the rendered message either.</item>
/// <item>String values and message templates that contain an e-mail or IPv4 address are masked.</item>
/// <item>The exception object is replaced by its type and stack trace: messages and <c>Data</c> can carry values
/// (a PostgreSQL unique violation quotes the duplicated e-mail). The full exception stays on the console.</item>
/// </list>
/// </summary>
public sealed class SensitivePropertyScrubber(ILogEventSink inner) : ILogEventSink, IDisposable
{
    private const string Masked = "[redacted]";

    // Words (camelCase / snake_case split) that mark a name as holding personal data or a secret.
    private static readonly string[] SensitiveFragments =
        ["email", "password", "passwd", "token", "authorization", "cookie", "secret", "phone", "address", "credential", "bearer"];

    // Identifiers and counters named after a sensitive thing carry no value: TokenCount, ApiKeyPrefix, AddressId…
    private static readonly string[] SafeSuffixes = ["count", "prefix", "id", "ids", "length"];

    private static readonly Regex Words = new(@"[A-Z]+(?![a-z])|[A-Z]?[a-z]+|\d+", RegexOptions.Compiled);
    // An e-mail address or an IPv4 address hiding in a free-text value: masked wherever they appear.
    private static readonly Regex PersonalText = new(
        @"[A-Za-z0-9._%+\-]+@[A-Za-z0-9.\-]+\.[A-Za-z]{2,}|\b(?:\d{1,3}\.){3}\d{1,3}\b", RegexOptions.Compiled);

    public void Emit(LogEvent logEvent)
    {
        inner.Emit(Scrub(logEvent));
    }

    public void Dispose()
    {
        (inner as IDisposable)?.Dispose();
    }

    public static LogEvent Scrub(LogEvent logEvent)
    {
        var properties = new List<LogEventProperty>(logEvent.Properties.Count + 2);
        foreach (var (name, value) in logEvent.Properties)
        {
            if (IsSensitiveName(name)) continue;
            properties.Add(new LogEventProperty(name, MaskText(value)));
        }

        if (logEvent.Exception is { } exception)
        {
            properties.Add(new LogEventProperty("exception.type", new ScalarValue(exception.GetType().FullName)));
            if (exception.StackTrace is { } stackTrace)
                properties.Add(new LogEventProperty("exception.stacktrace", new ScalarValue(stackTrace)));
        }

        var template = logEvent.MessageTemplate;
        if (PersonalText.IsMatch(template.Text))
            template = new MessageTemplateParser().Parse(PersonalText.Replace(template.Text, Masked));

        return logEvent is { TraceId: { } traceId, SpanId: { } spanId }
            ? new LogEvent(logEvent.Timestamp, logEvent.Level, exception: null, template, properties, traceId, spanId)
            : new LogEvent(logEvent.Timestamp, logEvent.Level, exception: null, template, properties);
    }

    /// <summary>True when the property name says it holds personal data or a secret.</summary>
    public static bool IsSensitiveName(string name)
    {
        var words = Words.Matches(name).Select(m => m.Value.ToLowerInvariant()).ToArray();
        if (words.Length == 0) return false;
        if (SafeSuffixes.Contains(words[^1])) return false;

        var joined = string.Concat(words);
        return SensitiveFragments.Any(joined.Contains)
            || words.Contains("ip")
            || words.Contains("key");
    }

    private static LogEventPropertyValue MaskText(LogEventPropertyValue value) => value switch
    {
        ScalarValue { Value: string s } when PersonalText.IsMatch(s) => new ScalarValue(PersonalText.Replace(s, Masked)),
        SequenceValue sequence => new SequenceValue(sequence.Elements.Select(MaskText)),
        StructureValue structure => new StructureValue(
            structure.Properties.Where(p => !IsSensitiveName(p.Name)).Select(p => new LogEventProperty(p.Name, MaskText(p.Value))),
            structure.TypeTag),
        DictionaryValue dictionary => new DictionaryValue(
            dictionary.Elements.Select(e => KeyValuePair.Create(e.Key, MaskText(e.Value)))),
        _ => value
    };
}
