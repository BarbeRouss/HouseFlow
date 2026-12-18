using FluentAssertions;
using HouseFlow.API.Configuration;
using HouseFlow.Application.Common;
using Microsoft.AspNetCore.Http;

namespace HouseFlow.UnitTests.Common;

/// <summary>#480 — « today » is the caller's calendar day, sent as a date; without it the server's UTC day applies.</summary>
public class BusinessDatesTests
{
    private static readonly DateOnly UtcToday = new(2026, 6, 15);

    // ---------------------------------------------------------------- the rule

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Resolve_WithoutValue_IsTheUtcDay(string? sent)
    {
        BusinessDates.Resolve(sent, UtcToday).Should().Be(UtcToday);
    }

    [Theory]
    [InlineData("2026-06-15", 2026, 6, 15)]
    [InlineData("2026-06-16", 2026, 6, 16)] // a browser ahead of UTC (Paris at 00:30)
    [InlineData("2026-06-14", 2026, 6, 14)] // a browser behind UTC (Los Angeles)
    [InlineData("2026-06-17", 2026, 6, 17)] // 2 days: the limit
    [InlineData("2026-06-13", 2026, 6, 13)]
    public void Resolve_WithinTwoDays_TakesTheDateSent(string sent, int y, int m, int d)
    {
        BusinessDates.Resolve(sent, UtcToday).Should().Be(new DateOnly(y, m, d));
    }

    [Theory]
    [InlineData("2026-06-18")] // 3 days ahead
    [InlineData("2026-06-12")] // 3 days behind
    [InlineData("2000-01-01")]
    [InlineData("2099-01-01")]
    public void Resolve_MoreThanTwoDaysAway_IsRefused(string sent)
    {
        var act = () => BusinessDates.Resolve(sent, UtcToday);

        act.Should().Throw<InvalidOperationException>().WithMessage("*today*");
    }

    [Theory]
    [InlineData("not a date")]
    [InlineData("2026-6-15")]
    [InlineData("15/06/2026")]
    [InlineData("2026-06-15T00:00:00Z")] // an instant is not a calendar day
    [InlineData("2026-02-30")]
    public void Resolve_UnreadableValue_IsRefused(string sent)
    {
        var act = () => BusinessDates.Resolve(sent, UtcToday);

        act.Should().Throw<InvalidOperationException>().WithMessage("*yyyy-MM-dd*");
    }

    [Fact]
    public void UtcDay_IsTheUtcDayOfTheInstant_NotTheParisOne()
    {
        // 22:30 UTC is already the next day in Paris, but the server only knows UTC.
        BusinessDates.UtcDay(new DateTimeOffset(2026, 6, 15, 22, 30, 0, TimeSpan.Zero)).Should().Be(UtcToday);
        BusinessDates.UtcDay(new DateTimeOffset(2026, 6, 16, 0, 30, 0, TimeSpan.FromHours(2))).Should().Be(UtcToday);
    }

    // ---------------------------------------------------------------- the request

    private static RequestBusinessDate ForRequest(string? query, DateTimeOffset? serverClock = null)
    {
        var context = new DefaultHttpContext();
        if (query is not null) context.Request.QueryString = new QueryString(query);
        return new RequestBusinessDate(
            new HttpContextAccessor { HttpContext = context },
            new FixedTimeProvider(serverClock ?? new DateTimeOffset(2026, 6, 15, 10, 0, 0, TimeSpan.Zero)));
    }

    [Fact]
    public void Request_WithTheTodayParameter_UsesIt()
    {
        ForRequest("?today=2026-06-16").Today.Should().Be(new DateOnly(2026, 6, 16));
    }

    [Fact]
    public void Request_WithoutTheParameter_UsesTheUtcDayOfTheServerClock()
    {
        ForRequest(null).Today.Should().Be(UtcToday);
        ForRequest("?limit=5", new DateTimeOffset(2026, 12, 31, 23, 59, 0, TimeSpan.Zero)).Today.Should().Be(new DateOnly(2026, 12, 31));
    }

    [Fact]
    public void Request_WithAnAbsurdParameter_IsRefused()
    {
        var request = ForRequest("?today=2000-01-01");

        var act = () => request.Today;

        act.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void Request_OutsideAnyHttpRequest_UsesTheUtcDay()
    {
        var jobScope = new RequestBusinessDate(new HttpContextAccessor(), new FixedTimeProvider(new DateTimeOffset(2026, 6, 15, 23, 0, 0, TimeSpan.Zero)));

        jobScope.Today.Should().Be(UtcToday);
    }

    [Fact]
    public void Request_Use_ReplacesTheDay_ForAnMcpToolArgument()
    {
        var request = ForRequest(null);

        request.Use("2026-06-16");
        request.Today.Should().Be(new DateOnly(2026, 6, 16));

        var act = () => request.Use("2026-07-01");
        act.Should().Throw<InvalidOperationException>();
    }
}
