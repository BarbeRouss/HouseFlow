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

    /// <summary>The device's maintenances as the API lists them: <c>GET /devices/{id}</c> (#524).</summary>
    private async Task<IEnumerable<MaintenanceWithStatusDto>> ListMaintenancesAsync() =>
        (await new DeviceService(_context, new MaintenanceCalculatorService(_business), new HouseMemberService(_context))
            .GetDeviceDetailAsync(_deviceId, _ownerId))!.Maintenances;

    private static DateOnly Date(int y, int m, int d) => new(y, m, d);

    private static MaintenancePreviewItemDto Item(
        int intervalMonths, DateOnly? last = null, bool fixedDate = false,
        int? day = null, int? month = null, int? year = null) =>
        new(day, month, year, intervalMonths, last, fixedDate ? ContractScheduleMode.FixedDate : null);

    private MaintenancePreviewResultDto PreviewOne(MaintenancePreviewItemDto item) =>
        Service().PreviewMaintenances(new MaintenancePreviewRequestDto(new[] { item })).Items.Single();

    // ---------------------------------------------------------------- the due date and the status

    [Fact]
    public void Preview_WithoutLastInterventionDate_AfterLastTime_HasNoDueDate_NoStatus()
    {
        // « À renseigner »: the application never guesses a date (no today + 30 days any more).
        var result = PreviewOne(Item(12));

        result.NextDueDate.Should().BeNull();
        result.Status.Should().Be(MaintenanceStatuses.ToFill);
        result.DaysUntilDue.Should().BeNull();
        PreviewOne(Item(1)).NextDueDate.Should().BeNull();
    }

    [Fact]
    public void Preview_Date_IsTheExactDayPlusThePeriod_AndItsStatus()
    {
        var recent = PreviewOne(Item(12, Today.AddMonths(-3)));
        recent.NextDueDate.Should().Be(Today.AddMonths(-3).AddMonths(12));
        recent.Status.Should().Be(MaintenanceStatuses.UpToDate);

        var old = PreviewOne(Item(12, Today.AddYears(-3)));
        old.NextDueDate.Should().Be(Today.AddYears(-3).AddMonths(12));
        old.Status.Should().Be(MaintenanceStatuses.Overdue);
        old.DaysUntilDue.Should().Be(old.NextDueDate!.Value.DayNumber - Today.DayNumber).And.BeNegative();

        var soon = PreviewOne(Item(12, Today.AddMonths(-12).AddDays(10)));
        soon.Status.Should().Be(MaintenanceStatuses.Pending);
    }

    [Fact]
    public void Preview_FixedDate_WithoutDate_IsTheFirstOccurrenceFromToday()
    {
        // The grid starts from the caller's today, today included.
        PreviewOne(Item(1, null, fixedDate: true, day: Today.Day)).NextDueDate.Should().Be(Today);

        var monthly = PreviewOne(Item(1, null, fixedDate: true, day: 9)).NextDueDate!.Value;
        monthly.Day.Should().Be(9);
        monthly.Should().BeOnOrAfter(Today).And.BeBefore(Today.AddMonths(1).AddDays(1));

        var yearly = PreviewOne(Item(12, null, fixedDate: true, day: 1, month: 10)).NextDueDate!.Value;
        (yearly.Month, yearly.Day).Should().Be((10, 1));
        yearly.Should().BeOnOrAfter(Today).And.BeBefore(Today.AddYears(1).AddDays(1));

        // 2 ans from 2027: the year sets the phase (2027, 2029, 2031…).
        var biennial = PreviewOne(Item(24, null, fixedDate: true, day: 1, month: 10, year: 2027)).NextDueDate!.Value;
        (biennial.Month, biennial.Day).Should().Be((10, 1));
        (biennial.Year % 2).Should().Be(1);
        biennial.Should().BeOnOrAfter(Today).And.BeBefore(Today.AddYears(2).AddDays(1));
    }

    [Fact]
    public void Preview_FixedDate_WithoutDate_IsNeverLate_WhateverTheGrid()
    {
        PreviewOne(Item(1, null, fixedDate: true, day: 9)).Status.Should().NotBe(MaintenanceStatuses.Overdue);
        PreviewOne(Item(1, null, fixedDate: true, day: Today.Day)).Status.Should().Be(MaintenanceStatuses.Pending); // due today: not late
    }

    [Fact]
    public void Preview_FixedDate_Date_IsTheOccurrenceAfterTheOneTheRecordCovers()
    {
        // A record on 10 May covers 1 May (nearest): due 1 June.
        PreviewOne(Item(1, Date(2026, 5, 10), fixedDate: true, day: 1)).NextDueDate.Should().Be(Date(2026, 6, 1));
        // Old enough: the next grid occurrence is in the past, the type is overdue straight away.
        var old = PreviewOne(Item(12, Date(2020, 1, 10), fixedDate: true, day: 1, month: 10));
        old.NextDueDate.Should().Be(Date(2020, 10, 1));
        old.Status.Should().Be(MaintenanceStatuses.Overdue);
        // 2 ans from 2027.
        PreviewOne(Item(24, Date(2026, 3, 14), fixedDate: true, day: 1, month: 10, year: 2027))
            .NextDueDate.Should().Be(Date(2027, 10, 1));
    }

    [Theory]
    [InlineData(3)]
    [InlineData(6)]
    [InlineData(12)]
    public void Preview_FixedDate_AYearTheGridDoesNotNeedIsIgnored_SoTheClientNeverDecidesWhetherToSendIt(int months)
    {
        var withYear = PreviewOne(Item(months, null, fixedDate: true, day: 1, month: 10, year: 2031));
        var without = PreviewOne(Item(months, null, fixedDate: true, day: 1, month: 10));

        withYear.NextDueDate.Should().Be(without.NextDueDate);
    }

    [Fact]
    public void Preview_OneResultPerItem_InTheOrderOfTheRequest()
    {
        var response = Service().PreviewMaintenances(new MaintenancePreviewRequestDto(new[]
        {
            Item(12),
            Item(6, Date(2026, 3, 1)),
            Item(24, Date(2026, 6, 1)),
        }));

        response.Items.Select(i => i.NextDueDate).Should().Equal(null, Date(2026, 9, 1), Date(2028, 6, 1));
    }

    [Fact]
    public async Task Preview_WritesNothing()
    {
        PreviewOne(Item(12, Date(2026, 3, 1)));

        (await _context.Maintenances.CountAsync()).Should().Be(0);
        (await _context.Interventions.CountAsync()).Should().Be(0);
    }

    [Fact]
    public void Preview_AnswerIsSerializedWithTheStatusAndDateOfTheContract()
    {
        var response = Service().PreviewMaintenances(new MaintenancePreviewRequestDto(new[]
        {
            Item(12, Today.AddYears(-3)),
            Item(12),
            Item(12, Today),
        }));

        // As the API serialises it (web defaults + string enums): « overdue » / « pending » / « up_to_date », a plain yyyy-MM-dd day.
        var options = new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web)
        {
            Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() },
        };
        using var json = System.Text.Json.JsonDocument.Parse(System.Text.Json.JsonSerializer.Serialize(response, options));
        var items = json.RootElement.GetProperty("items").EnumerateArray().ToList();

        items.Select(i => i.GetProperty("status").GetString()).Should().Equal("overdue", "to_fill", "up_to_date");
        items[1].GetProperty("nextDueDate").ValueKind.Should().Be(System.Text.Json.JsonValueKind.Null); // « À renseigner »
        items[0].GetProperty("nextDueDate").GetString().Should().Be(Today.AddYears(-3).AddMonths(12).ToString("yyyy-MM-dd"));
    }

    // ---------------------------------------------------------------- the same refusals as the creation

    [Theory]
    [InlineData(0)]
    [InlineData(-3)]
    [InlineData(121)]
    public void Preview_IntervalOutOfRange_IsRefused(int months)
    {
        var preview = () => PreviewOne(Item(months));

        preview.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void Preview_FixedDateWithoutAnAnchor_IsRefused()
    {
        var preview = () => PreviewOne(Item(12, null, fixedDate: true));

        preview.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void Preview_AnAnchorWithoutAFixedDate_IsRefused()
    {
        var preview = () => PreviewOne(Item(12, null, day: 1, month: 10));

        preview.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void Preview_ADateInTheFuture_IsRefused_AgainstTheCallersToday()
    {
        var preview = () => PreviewOne(Item(12, Today.AddDays(1)));

        preview.Should().Throw<InvalidOperationException>();
        // Today itself is fine.
        PreviewOne(Item(12, Today)).NextDueDate.Should().Be(Today.AddMonths(12));
    }

    [Fact]
    public void Preview_ADateBefore1900_IsRefused()
    {
        var preview = () => PreviewOne(Item(12, Date(1899, 12, 31)));

        preview.Should().Throw<InvalidOperationException>();
    }

    // ---------------------------------------------------------------- contract: preview == creation

    [Fact]
    public async Task Preview_GivesTheSameDueDateAndStatusAsTheCreationReadsBack()
    {
        await SeedDeviceAsync();
        var cases = new[]
        {
            Item(12),
            Item(6, Today.AddMonths(-5)),
            Item(1, Today.AddDays(-20), fixedDate: true, day: 1),
            Item(12, null, fixedDate: true, day: 31, month: 10),
            Item(3, Today.AddMonths(-2), fixedDate: true, day: 15, month: 11),
            Item(24, null, fixedDate: true, day: 1, month: 10, year: 2027),
            Item(18, Date(2020, 1, 10), fixedDate: true, day: 15, month: 1, year: 2026),
            Item(12, null, fixedDate: true, day: 1, month: 10, year: 2031), // a year the grid does not need
            Item(7, Today.AddMonths(-6)),
            Item(1),
        };
        var previews = Service().PreviewMaintenances(new MaintenancePreviewRequestDto(cases)).Items.ToList();

        for (var i = 0; i < cases.Length; i++)
        {
            var c = cases[i];
            var created = await Service().CreateMaintenanceAsync(_deviceId, new CreateMaintenanceRequestDto(
                $"Type {i}", c.IntervalMonths, c.LastInterventionDate,
                c.ScheduleMode is { } mode ? Enum.Parse<Core.Entities.ScheduleMode>(mode.ToString()) : null,
                c.AnchorDay, c.AnchorMonth, c.AnchorYear), _ownerId);

            var read = (await ListMaintenancesAsync()).Single(t => t.Id == created.Id);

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
        var type = await Service().CreateMaintenanceAsync(_deviceId, new CreateMaintenanceRequestDto("Entretien", 12, Date(2026, 6, 1)), _ownerId);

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
