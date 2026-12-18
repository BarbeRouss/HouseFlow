using FluentAssertions;
using HouseFlow.Application.Common;
using HouseFlow.Application.DTOs;
using HouseFlow.Application.Services;
using HouseFlow.Core.Entities;
using HouseFlow.Infrastructure.Data;
using HouseFlow.UnitTests.Common;
using Microsoft.EntityFrameworkCore;
using ContractScheduleMode = HouseFlow.Contracts.ScheduleMode;

namespace HouseFlow.UnitTests.Services;

/// <summary>
/// #479 — <c>POST /maintenances/preview</c>: the backend alone computes the due date and the status a form previews.
/// The preview goes through the creation path (<c>MaintenanceFactory.Create</c>), so it must give the very due date and status a
/// maintenance created with the same values then reads back; the due-date rules themselves are tested in
/// <c>MaintenanceCalculatorServiceTests</c>, <c>MaintenanceFixedDateScheduleTests</c> and <c>MaintenanceNoPeriodTests</c>.
/// </summary>
public class MaintenancePreviewTests
{
    // « Today » of the caller: the day before the server's UTC day (the browser of a user west of Greenwich, shortly after
    // midnight UTC), so a rule that reads the server's day instead of the caller's shows. The services stamp CreatedAt with the
    // system clock, hence this day rather than a fixed one.
    private static readonly DateOnly Today = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-1);

    private readonly FixedBusinessDate _business = new(Today);

    private readonly HouseFlowDbContext _context = new(new DbContextOptionsBuilder<HouseFlowDbContext>()
        .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
        .Options);

    private readonly Guid _ownerId = Guid.NewGuid();
    private Guid _deviceId;

    private MaintenanceService Service() =>
        new(_context, new MaintenanceCalculatorService(_business), new HouseMemberService(_context));

    private static DateOnly Date(int y, int m, int d) => new(y, m, d);

    private static LastInterventionDto Unknown => new(null, LastInterventionKind.Unknown, null, null);
    private static LastInterventionDto OnDay(DateOnly day) => new(day, LastInterventionKind.Date, null, null);

    private static MaintenancePreviewItemDto Item(
        int intervalMonths, LastInterventionDto? last = null, bool fixedDate = false,
        int? day = null, int? month = null, int? year = null) =>
        new(day, month, year, intervalMonths, last, fixedDate ? ContractScheduleMode.FixedDate : null);

    private MaintenancePreviewResultDto PreviewOne(MaintenancePreviewItemDto item) =>
        Service().PreviewMaintenances(new MaintenancePreviewRequestDto(new[] { item })).Items.Single();

    // ---------------------------------------------------------------- the due date and the status

    [Fact]
    public void Preview_IsTheDueDateAndStatusOfTheCreatedType_InTheCallersToday()
    {
        // « Je ne sais pas »: today + 30 days (R2), with the caller's today (not the server's UTC day).
        var result = PreviewOne(Item(12, Unknown));

        result.NextDueDate.Should().Be(Today.AddDays(30));
        result.Status.Should().Be(MaintenanceStatuses.Pending); // 30 days < 37 days (10 % of a year)
    }

    [Fact]
    public void Preview_WithoutLastIntervention_IsUnknown()
    {
        PreviewOne(Item(12)).NextDueDate.Should().Be(Today.AddDays(30));
        PreviewOne(Item(1)).Status.Should().Be(MaintenanceStatuses.UpToDate); // 30 days, window 3-4 days
    }

    [Fact]
    public void Preview_Date_IsTheExactDayPlusThePeriod_AndItsStatus()
    {
        var recent = PreviewOne(Item(12, OnDay(Today.AddMonths(-3))));
        recent.NextDueDate.Should().Be(Today.AddMonths(-3).AddMonths(12));
        recent.Status.Should().Be(MaintenanceStatuses.UpToDate);

        var old = PreviewOne(Item(12, OnDay(Today.AddYears(-3))));
        old.NextDueDate.Should().Be(Today.AddYears(-3).AddMonths(12));
        old.Status.Should().Be(MaintenanceStatuses.Overdue);

        var soon = PreviewOne(Item(12, OnDay(Today.AddMonths(-12).AddDays(10))));
        soon.Status.Should().Be(MaintenanceStatuses.Pending);
    }

    [Fact]
    public void Preview_FixedDate_Unknown_IsTheFirstOccurrenceFromTodayPlus30()
    {
        var from = Today.AddDays(30);

        var monthly = PreviewOne(Item(1, Unknown, fixedDate: true, day: 15)).NextDueDate;
        monthly.Day.Should().Be(15);
        monthly.Should().BeOnOrAfter(from).And.BeBefore(from.AddMonths(1).AddDays(1));

        var yearly = PreviewOne(Item(12, Unknown, fixedDate: true, day: 1, month: 10)).NextDueDate;
        (yearly.Month, yearly.Day).Should().Be((10, 1));
        yearly.Should().BeOnOrAfter(from).And.BeBefore(from.AddYears(1).AddDays(1));

        // 2 ans from 2027: the year sets the phase (2027, 2029, 2031…).
        var biennial = PreviewOne(Item(24, Unknown, fixedDate: true, day: 1, month: 10, year: 2027)).NextDueDate;
        (biennial.Month, biennial.Day).Should().Be((10, 1));
        (biennial.Year % 2).Should().Be(1);
        biennial.Should().BeOnOrAfter(from).And.BeBefore(from.AddYears(2).AddDays(1));
    }

    [Fact]
    public void Preview_FixedDate_Date_IsTheOccurrenceAfterTheOneTheRecordCovers()
    {
        // A record on 10 May covers 1 May (nearest): due 1 June.
        PreviewOne(Item(1, OnDay(Date(2026, 5, 10)), fixedDate: true, day: 1)).NextDueDate.Should().Be(Date(2026, 6, 1));
        // Old enough: the next grid occurrence is in the past, the type is overdue straight away.
        var old = PreviewOne(Item(12, OnDay(Date(2020, 1, 10)), fixedDate: true, day: 1, month: 10));
        old.NextDueDate.Should().Be(Date(2020, 10, 1));
        old.Status.Should().Be(MaintenanceStatuses.Overdue);
        // 2 ans from 2027.
        PreviewOne(Item(24, OnDay(Date(2026, 3, 14)), fixedDate: true, day: 1, month: 10, year: 2027))
            .NextDueDate.Should().Be(Date(2027, 10, 1));
    }

    [Theory]
    [InlineData(3)]
    [InlineData(6)]
    [InlineData(12)]
    public void Preview_FixedDate_AYearTheGridDoesNotNeedIsIgnored_SoTheClientNeverDecidesWhetherToSendIt(int months)
    {
        var withYear = PreviewOne(Item(months, Unknown, fixedDate: true, day: 1, month: 10, year: 2031));
        var without = PreviewOne(Item(months, Unknown, fixedDate: true, day: 1, month: 10));

        withYear.NextDueDate.Should().Be(without.NextDueDate);
    }

    [Fact]
    public void Preview_OneResultPerItem_InTheOrderOfTheRequest()
    {
        var response = Service().PreviewMaintenances(new MaintenancePreviewRequestDto(new[]
        {
            Item(12, Unknown),
            Item(6, OnDay(Date(2026, 3, 1))),
            Item(24, OnDay(Date(2026, 6, 1))),
        }));

        response.Items.Select(i => i.NextDueDate).Should().Equal(Today.AddDays(30), Date(2026, 9, 1), Date(2028, 6, 1));
    }

    [Fact]
    public async Task Preview_WritesNothing()
    {
        PreviewOne(Item(12, OnDay(Date(2026, 3, 1))));

        (await _context.Maintenances.CountAsync()).Should().Be(0);
        (await _context.Interventions.CountAsync()).Should().Be(0);
    }

    [Fact]
    public void Preview_AnswerIsSerializedWithTheStatusAndDateOfTheContract()
    {
        var response = Service().PreviewMaintenances(new MaintenancePreviewRequestDto(new[]
        {
            Item(12, OnDay(Today.AddYears(-3))),
            Item(12, Unknown),
            Item(12, OnDay(Today)),
        }));

        // As the API serialises it (web defaults + string enums): « overdue » / « pending » / « up_to_date », a plain yyyy-MM-dd day.
        var options = new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web)
        {
            Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() },
        };
        using var json = System.Text.Json.JsonDocument.Parse(System.Text.Json.JsonSerializer.Serialize(response, options));
        var items = json.RootElement.GetProperty("items").EnumerateArray().ToList();

        items.Select(i => i.GetProperty("status").GetString()).Should().Equal("overdue", "pending", "up_to_date");
        items[1].GetProperty("nextDueDate").GetString().Should().Be(Today.AddDays(30).ToString("yyyy-MM-dd"));
    }

    // ---------------------------------------------------------------- the same refusals as the creation

    [Theory]
    [InlineData(0)]
    [InlineData(-3)]
    [InlineData(121)]
    public void Preview_IntervalOutOfRange_IsRefused(int months)
    {
        var preview = () => PreviewOne(Item(months, Unknown));

        preview.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void Preview_FixedDateWithoutAnAnchor_IsRefused()
    {
        var preview = () => PreviewOne(Item(12, Unknown, fixedDate: true));

        preview.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void Preview_AnAnchorWithoutAFixedDate_IsRefused()
    {
        var preview = () => PreviewOne(Item(12, Unknown, day: 1, month: 10));

        preview.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void Preview_ADateInTheFuture_IsRefused_AgainstTheCallersToday()
    {
        var preview = () => PreviewOne(Item(12, OnDay(Today.AddDays(1))));

        preview.Should().Throw<InvalidOperationException>();
        // Today itself is fine.
        PreviewOne(Item(12, OnDay(Today))).NextDueDate.Should().Be(Today.AddMonths(12));
    }

    [Fact]
    public void Preview_DateKindWithoutADate_IsRefused()
    {
        var preview = () => PreviewOne(Item(12, new LastInterventionDto(null, LastInterventionKind.Date, null, null)));

        preview.Should().Throw<InvalidOperationException>();
    }

    // ---------------------------------------------------------------- contract: preview == creation

    [Fact]
    public async Task Preview_GivesTheSameDueDateAndStatusAsTheCreationReadsBack()
    {
        await SeedDeviceAsync();
        var cases = new[]
        {
            Item(12, Unknown),
            Item(6, OnDay(Today.AddMonths(-5))),
            Item(1, OnDay(Today.AddDays(-20)), fixedDate: true, day: 1),
            Item(12, Unknown, fixedDate: true, day: 31, month: 10),
            Item(3, OnDay(Today.AddMonths(-2)), fixedDate: true, day: 15, month: 11),
            Item(24, Unknown, fixedDate: true, day: 1, month: 10, year: 2027),
            Item(18, OnDay(Date(2020, 1, 10)), fixedDate: true, day: 15, month: 1, year: 2026),
            Item(12, Unknown, fixedDate: true, day: 1, month: 10, year: 2031), // a year the grid does not need
            Item(7, OnDay(Today.AddMonths(-6))),
            Item(1, Unknown),
        };
        var previews = Service().PreviewMaintenances(new MaintenancePreviewRequestDto(cases)).Items.ToList();

        for (var i = 0; i < cases.Length; i++)
        {
            var c = cases[i];
            var created = await Service().CreateMaintenanceAsync(_deviceId, new CreateMaintenanceRequestDto(
                $"Type {i}", c.IntervalMonths, c.LastIntervention,
                c.ScheduleMode is { } mode ? Enum.Parse<Core.Entities.ScheduleMode>(mode.ToString()) : null,
                c.AnchorDay, c.AnchorMonth, c.AnchorYear), _ownerId);

            var read = (await Service().GetDeviceMaintenancesAsync(_deviceId, _ownerId)).Single(t => t.Id == created.Id);

            read.NextDueDate.Should().Be(previews[i].NextDueDate, $"case {i}");
            read.Status.Should().Be(previews[i].Status, $"case {i}");
        }
    }

    // ---------------------------------------------------------------- « Prochain : … » after a record

    [Fact]
    public async Task CreateIntervention_AnswersWithTheNextDueDateOfTheMaintenance()
    {
        await SeedDeviceAsync();
        var type = await Service().CreateMaintenanceAsync(_deviceId, new CreateMaintenanceRequestDto("Entretien", 12, null), _ownerId);

        var done = await Service().CreateInterventionAsync(type.Id,
            new CreateInterventionRequestDto(cost: null, date: Date(2026, 6, 10), notes: null, provider: null), _ownerId);

        done.MaintenanceNextDueDate.Should().Be(Date(2027, 6, 10));
    }

    [Fact]
    public async Task CreateIntervention_BackDatedRecord_DoesNotMoveTheNextDueDate()
    {
        await SeedDeviceAsync();
        var type = await Service().CreateMaintenanceAsync(_deviceId, new CreateMaintenanceRequestDto("Entretien", 12, OnDay(Date(2026, 6, 1))), _ownerId);

        var done = await Service().CreateInterventionAsync(type.Id,
            new CreateInterventionRequestDto(cost: null, date: Date(2026, 1, 10), notes: null, provider: null), _ownerId);

        done.MaintenanceNextDueDate.Should().Be(Date(2027, 6, 1));
    }

    [Fact]
    public async Task CreateIntervention_FixedDate_IsTheGridOccurrenceAfterTheOneCovered()
    {
        await SeedDeviceAsync();
        var type = await Service().CreateMaintenanceAsync(_deviceId,
            new CreateMaintenanceRequestDto("Ramonage", 12, null, Core.Entities.ScheduleMode.FixedDate, 1, 10), _ownerId);

        var done = await Service().CreateInterventionAsync(type.Id,
            new CreateInterventionRequestDto(cost: null, date: Date(2026, 6, 10), notes: null, provider: null), _ownerId);

        done.MaintenanceNextDueDate.Should().Be(Date(2027, 10, 1));
    }

    [Fact]
    public async Task CreateIntervention_WithoutPeriod_HasNoNextDueDate()
    {
        await SeedDeviceAsync();
        var type = await Service().CreateMaintenanceAsync(_deviceId, new CreateMaintenanceRequestDto("Piles", null, null), _ownerId);

        var done = await Service().CreateInterventionAsync(type.Id,
            new CreateInterventionRequestDto(cost: null, date: Date(2026, 6, 10), notes: null, provider: null), _ownerId);

        done.MaintenanceNextDueDate.Should().BeNull();
    }

    // ---------------------------------------------------------------- helpers

    private async Task SeedDeviceAsync()
    {
        var now = DateTime.UtcNow;
        _context.Users.Add(new User { Id = _ownerId, Email = "owner@example.com", FirstName = "A", LastName = "B", PasswordHash = "x", CreatedAt = now });
        var house = new House { Id = Guid.NewGuid(), Name = "Maison", UserId = _ownerId, CreatedAt = now };
        _deviceId = Guid.NewGuid();
        _context.Houses.Add(house);
        _context.Devices.Add(new Device { Id = _deviceId, Name = "Chaudière", Type = "Chaudière Gaz", HouseId = house.Id, CreatedAt = now });
        await _context.SaveChangesAsync();
    }
}
