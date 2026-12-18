using HouseFlow.Application.Common;
using HouseFlow.Application.Interfaces;

namespace HouseFlow.API.Configuration;

/// <summary>
/// « Today » of the current request (<see cref="IBusinessDate"/>): the <c>today</c> query parameter sent by the browser, else
/// the UTC date of the server clock (API key, MCP, scheduled jobs, demo seed). Read once per request, and only when a computation
/// needs it: a malformed value, or one more than <see cref="BusinessDates.MaxSkewDays"/> days from the UTC date, throws
/// <see cref="InvalidOperationException"/>, which the API answers with a 400 <c>validation_failed</c>.
/// An MCP tool takes it from its own <c>today</c> argument instead (<see cref="Use"/>).
/// </summary>
public sealed class RequestBusinessDate : IBusinessDate
{
    private readonly IHttpContextAccessor _accessor;
    private readonly TimeProvider _time;
    private DateOnly? _today;

    public RequestBusinessDate(IHttpContextAccessor accessor, TimeProvider time)
    {
        _accessor = accessor;
        _time = time;
    }

    public DateOnly Today => _today ??= Resolve(_accessor.HttpContext?.Request.Query[BusinessDates.TodayParameter].ToString());

    /// <summary>Applies the date a caller sent by another way than the query string (an MCP tool argument).</summary>
    public void Use(string? sent) => _today = Resolve(sent);

    private DateOnly Resolve(string? sent) => BusinessDates.Resolve(sent, BusinessDates.UtcDay(_time.GetUtcNow()));
}
