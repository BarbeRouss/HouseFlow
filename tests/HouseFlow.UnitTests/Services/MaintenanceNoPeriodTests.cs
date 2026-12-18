using FluentAssertions;
using HouseFlow.Application.Common;
using HouseFlow.Application.DTOs;
using HouseFlow.Application.Services;
using HouseFlow.Core.Entities;
using HouseFlow.Infrastructure.Data;
using HouseFlow.UnitTests.Validation;
using Microsoft.EntityFrameworkCore;

namespace HouseFlow.UnitTests.Services;

/// <summary>
/// #420 — « Sans période » (<see cref="Maintenance.IntervalMonths"/> null): no due date, no status, left out of every aggregate;
/// switching between a period and no period. HTTP-level rules (400 bodies, export) are in the integration tests.
/// </summary>
public class MaintenanceNoPeriodTests
{
    // 2026-06-15 10:00 UTC = 12:00 in Paris.
    private static readonly FixedTimeProvider Clock = new(new DateTimeOffset(2026, 6, 15, 10, 0, 0, TimeSpan.Zero));
    private readonly MaintenanceCalculatorService _sut = new(Clock);

    // The services stamp CreatedAt / baselines with the system clock: their tests use the system clock too.
    private readonly MaintenanceCalculatorService _real = new();

    private static readonly LastInterventionDto Older = new(null, LastInterventionKind.Older, null, null);
    private static readonly LastInterventionDto Unknown = new(null, LastInterventionKind.Unknown, null, null);

    private static DateTime Date(int y, int m, int d) => new(y, m, d, 0, 0, 0, DateTimeKind.Utc);

    private static MaintenanceSnapshot Snapshot(
        int? intervalMonths, DateTime? last = null, DateTime? baseline = null, string name = "Type") =>
        new(Guid.NewGuid(), name, intervalMonths, ScheduleMode.AfterLastTime, null, null, null, Guid.NewGuid(),
            Date(2026, 1, 1), baseline, last);

    #region Schedule

    [Fact]
    public void Schedule_HasPeriod_IsFalseOnlyForANullInterval()
    {
        foreach (var intervalMonths in new int?[] { null, 1, 3, 6, 12, 24, 7, 120 })
            new MaintenanceSchedule(intervalMonths).HasPeriod.Should().Be(intervalMonths is not null);
    }

    [Fact]
    public void Schedule_WithoutInterval_HasNoDueDate_NeverFallingBackToAYear()
    {
        var schedule = new MaintenanceSchedule(null);

        var next = () => schedule.NextDue(Date(2026, 3, 1));
        var window = () => schedule.PeriodDaysAfter(Date(2026, 3, 1));
        var noHistory = () => schedule.NoHistoryDue(Date(2026, 3, 1), Date(2026, 1, 1));

        next.Should().Throw<InvalidOperationException>();
        window.Should().Throw<InvalidOperationException>();
        noHistory.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void Validate_NullInterval_AcceptsABareSchedule()
    {
        var validate = () => MaintenanceSchedule.Validate(null, ScheduleMode.AfterLastTime, null, null);

        validate.Should().NotThrow();
    }

    [Theory]
    [InlineData(ScheduleMode.FixedDate, 1, null, null)]       // fixed date
    [InlineData(ScheduleMode.FixedDate, null, null, null)]    // fixed date, no anchor
    [InlineData(ScheduleMode.AfterLastTime, 1, null, null)]   // anchor day
    [InlineData(ScheduleMode.AfterLastTime, null, 10, null)]  // anchor month
    [InlineData(ScheduleMode.AfterLastTime, null, null, 2027)] // anchor year
    public void Validate_NullInterval_RefusesWhatBelongsToAPeriod(ScheduleMode mode, int? anchorDay, int? anchorMonth, int? anchorYear)
    {
        var validate = () => MaintenanceSchedule.Validate(null, mode, anchorDay, anchorMonth, anchorYear);

        validate.Should().Throw<InvalidOperationException>();
    }

    #endregion

    #region Calculator

    [Fact]
    public void CalculateMaintenanceWithStatus_NoPeriod_HasNeutralStatusAndNoDueDate_ButKeepsTheLastRecord()
    {
        var result = _sut.CalculateMaintenanceWithStatus(Snapshot(null, last: Date(2024, 1, 10)));

        result.Status.Should().Be(MaintenanceStatuses.None);
        result.NextDueDate.Should().BeNull();
        result.LastInterventionDate.Should().Be(Date(2024, 1, 10)); // however old: never « En retard »
    }

    [Fact]
    public void CalculateMaintenanceWithStatus_NoPeriod_WithoutRecord_IsNeutralToo()
    {
        var result = _sut.CalculateMaintenanceWithStatus(Snapshot(null));

        result.Status.Should().Be(MaintenanceStatuses.None);
        result.NextDueDate.Should().BeNull();
        result.LastInterventionDate.Should().BeNull();
    }

    [Fact]
    public void CalculateNextDueDate_NoPeriod_Throws()
    {
        var next = () => _sut.CalculateNextDueDate(Snapshot(null, last: Date(2026, 1, 1)));

        next.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void Summarize_IgnoresNoPeriodTypes_NeitherInTheTotalNorInTheScore()
    {
        var overdue = Snapshot(12, last: Date(2024, 1, 1));
        var upToDate = Snapshot(12, last: Date(2026, 5, 1));
        var none = Snapshot(null, last: Date(2026, 6, 1));
        var neverRecorded = Snapshot(null);

        var summary = _sut.Summarize(new[] { overdue, upToDate, none, neverRecorded });

        summary.Total.Should().Be(2);
        summary.Overdue.Should().Be(1);
        summary.UpToDate.Should().Be(1);
        summary.Pending.Should().Be(0);
        summary.Status.Should().Be(MaintenanceStatuses.Overdue);
        summary.Score.Should().Be(50);
    }

    [Fact]
    public void Summarize_OnlyNoPeriodTypes_IsNeutral_NeverUpToDate()
    {
        var summary = _sut.Summarize(new[] { Snapshot(null, last: Date(2026, 6, 1)), Snapshot(null) });

        summary.Total.Should().Be(0);
        summary.UpToDate.Should().Be(0);
        summary.Overdue.Should().Be(0);
        summary.Status.Should().Be(MaintenanceStatuses.None);
    }

    [Fact]
    public void Summarize_UpToDateTypeNextToANoPeriodOne_StaysUpToDate()
    {
        var summary = _sut.Summarize(new[] { Snapshot(12, last: Date(2026, 5, 1)), Snapshot(null) });

        summary.Status.Should().Be(MaintenanceStatuses.UpToDate);
        summary.Total.Should().Be(1);
        summary.Score.Should().Be(100);
    }

    [Fact]
    public void MostUrgent_ExcludesNoPeriodTypes()
    {
        var annual = Snapshot(12, last: Date(2026, 5, 1), name: "Chaudière");

        _sut.MostUrgent(new[] { Snapshot(null, name: "Piles"), annual })!.Name.Should().Be("Chaudière");
        _sut.MostUrgent(new[] { Snapshot(null), Snapshot(null, last: Date(2026, 6, 1)) }).Should().BeNull();
    }

    #endregion

    #region Services (in-memory)

    private readonly HouseFlowDbContext _context = new(new DbContextOptionsBuilder<HouseFlowDbContext>()
        .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
        .Options);

    private readonly Guid _ownerId = Guid.NewGuid();
    private Guid _houseId;
    private Guid _deviceId;

    private MaintenanceService CreateService() =>
        new(_context, _real, new HouseMemberService(_context));

    private async Task SeedDeviceAsync()
    {
        _context.Users.Add(new User { Id = _ownerId, Email = "owner@example.com", FirstName = "A", LastName = "B", PasswordHash = "x", CreatedAt = DateTime.UtcNow });
        var house = new House { Id = Guid.NewGuid(), Name = "Maison", UserId = _ownerId, CreatedAt = DateTime.UtcNow };
        _context.Houses.Add(house);
        _houseId = house.Id;
        _deviceId = Guid.NewGuid();
        _context.Devices.Add(new Device { Id = _deviceId, Name = "Détecteur", Type = "Détecteur de Fumée", HouseId = house.Id, CreatedAt = DateTime.UtcNow });
        await _context.SaveChangesAsync();
    }

    private async Task<MaintenanceDto> CreateAsync(
        int? intervalMonths, string name = "Piles", ScheduleMode? mode = null,
        int? anchorDay = null, int? anchorMonth = null, LastInterventionDto? last = null)
    {
        if (_deviceId == Guid.Empty) await SeedDeviceAsync();
        return await CreateService().CreateMaintenanceAsync(_deviceId,
            new CreateMaintenanceRequestDto(name, intervalMonths, last, mode, anchorDay, anchorMonth), _ownerId);
    }

    private async Task<MaintenanceDto?> UpdateAsync(
        Guid maintenanceId, Optional<int?> intervalMonths = default, ScheduleMode? mode = null,
        int? anchorDay = null, int? anchorMonth = null, LastInterventionDto? last = null) =>
        await CreateService().UpdateMaintenanceAsync(maintenanceId,
            new UpdateMaintenanceRequestDto(Name: null, IntervalMonths: intervalMonths,
                ScheduleMode: mode, AnchorDay: anchorDay, AnchorMonth: anchorMonth, LastIntervention: last), _ownerId);

    /// <summary>An explicit null interval in an update: « Sans période » (<c>default</c> leaves the interval unchanged).</summary>
    private static readonly Optional<int?> NoPeriod = Optional<int?>.Of(null);

    private Task<Maintenance> StoredAsync(Guid maintenanceId) => _context.Maintenances.AsNoTracking().SingleAsync(t => t.Id == maintenanceId);

    private async Task<MaintenanceWithStatusDto> ReadAsync(Guid maintenanceId) =>
        (await CreateService().GetDeviceMaintenancesAsync(_deviceId, _ownerId)).Single(t => t.Id == maintenanceId);

    private async Task LogAsync(Guid maintenanceId, DateTime date) =>
        await CreateService().CreateInterventionAsync(maintenanceId, new CreateInterventionRequestDto(date: date, cost: null, provider: null, notes: null), _ownerId);

    [Fact]
    public async Task Create_NoPeriod_StoresNoBaseline_NoRecord_AndReadsBackWithoutDueDate()
    {
        var created = await CreateAsync(null);

        created.IntervalMonths.Should().BeNull();
        created.ScheduleMode.Should().Be(ScheduleMode.AfterLastTime);
        var stored = await StoredAsync(created.Id);
        stored.BaselineDueDate.Should().BeNull();
        (await _context.Interventions.CountAsync()).Should().Be(0);

        var read = await ReadAsync(created.Id);
        read.Status.Should().Be(MaintenanceStatuses.None);
        read.NextDueDate.Should().BeNull();
        read.LastInterventionDate.Should().BeNull();
    }

    [Fact]
    public async Task Create_NoPeriod_Refuses_WhatBelongsToAPeriod()
    {
        (await FluentActions.Awaiting(() => CreateAsync(null, mode: ScheduleMode.FixedDate, anchorDay: 1)).Should().ThrowAsync<InvalidOperationException>()).Which.Message.Should().Contain("intervalMonths");
        await FluentActions.Awaiting(() => CreateAsync(null, anchorDay: 1)).Should().ThrowAsync<InvalidOperationException>();
        await FluentActions.Awaiting(() => CreateAsync(null, last: Older)).Should().ThrowAsync<InvalidOperationException>();
        (await _context.Maintenances.CountAsync()).Should().Be(0);
    }

    [Fact]
    public async Task Create_NoPeriod_ToleratesTheDefaultUnknownChoice()
    {
        var created = await CreateAsync(null, last: Unknown);

        (await StoredAsync(created.Id)).BaselineDueDate.Should().BeNull();
    }

    [Fact]
    public async Task CreateIntervention_OnANoPeriodType_ShowsAsTheLastRecord_StillWithoutStatus()
    {
        var created = await CreateAsync(null);

        await LogAsync(created.Id, Date(2026, 6, 1));

        var read = await ReadAsync(created.Id);
        read.LastInterventionDate.Should().Be(Date(2026, 6, 1));
        read.Status.Should().Be(MaintenanceStatuses.None);
        read.NextDueDate.Should().BeNull();
    }

    [Fact]
    public async Task Update_PeriodToNone_ResetsModeAnchorIntervalAndBaseline_KeepsTheHistory()
    {
        var created = await CreateAsync(12, mode: ScheduleMode.FixedDate, anchorDay: 1, anchorMonth: 10);
        await LogAsync(created.Id, Date(2026, 5, 1));

        var updated = await UpdateAsync(created.Id, NoPeriod);

        updated!.IntervalMonths.Should().BeNull();
        var stored = await StoredAsync(created.Id);
        stored.ScheduleMode.Should().Be(ScheduleMode.AfterLastTime);
        stored.AnchorDay.Should().BeNull();
        stored.AnchorMonth.Should().BeNull();
        stored.IntervalMonths.Should().BeNull();
        stored.BaselineDueDate.Should().BeNull();
        (await _context.Interventions.CountAsync(i => i.MaintenanceId == created.Id)).Should().Be(1);
        var read = await ReadAsync(created.Id);
        read.Status.Should().Be(MaintenanceStatuses.None);
        read.NextDueDate.Should().BeNull();
        read.LastInterventionDate.Should().Be(Date(2026, 5, 1));
    }

    [Fact]
    public async Task Update_IntervalToNoPeriod_ClearsTheInterval()
    {
        var created = await CreateAsync(18);

        await UpdateAsync(created.Id, NoPeriod);

        var stored = await StoredAsync(created.Id);
        stored.IntervalMonths.Should().BeNull();
    }

    [Fact]
    public async Task Update_ToNone_Refuses_WhatBelongsToAPeriod_AndStoresNothing()
    {
        var created = await CreateAsync(12);

        await FluentActions.Awaiting(() => UpdateAsync(created.Id, NoPeriod, mode: ScheduleMode.FixedDate, anchorDay: 1)).Should().ThrowAsync<InvalidOperationException>();
        await FluentActions.Awaiting(() => UpdateAsync(created.Id, NoPeriod, anchorDay: 3)).Should().ThrowAsync<InvalidOperationException>();
        await FluentActions.Awaiting(() => UpdateAsync(created.Id, NoPeriod, last: Older)).Should().ThrowAsync<InvalidOperationException>();

        (await StoredAsync(created.Id)).IntervalMonths.Should().Be(12);
    }

    [Fact]
    public async Task Update_OnANoPeriodType_WithoutIntervalMonths_StaysNoPeriod_AndRefusesAnAnchor()
    {
        var created = await CreateAsync(null);

        var renamed = await CreateService().UpdateMaintenanceAsync(created.Id,
            new UpdateMaintenanceRequestDto(Name: "Piles de la télécommande"), _ownerId);

        renamed!.IntervalMonths.Should().BeNull();
        renamed.Name.Should().Be("Piles de la télécommande");
        await FluentActions.Awaiting(() => CreateService().UpdateMaintenanceAsync(created.Id,
            new UpdateMaintenanceRequestDto(Name: null, AnchorDay: 1), _ownerId))
            .Should().ThrowAsync<InvalidOperationException>();
    }

    [Fact]
    public async Task Update_NoneToPeriod_WithoutRecord_DefaultsToIDontKnow_FromTheDayOfTheSwitch()
    {
        var created = await CreateAsync(null);

        await UpdateAsync(created.Id, 12);

        var stored = await StoredAsync(created.Id);
        stored.ScheduleMode.Should().Be(ScheduleMode.AfterLastTime);
        stored.BaselineDueDate.Should().Be(_real.Today.AddDays(30)); // not creation + 30: it would be overdue at once
        var read = await ReadAsync(created.Id);
        read.NextDueDate.Should().Be(_real.Today.AddDays(30));
        read.Status.Should().NotBe(MaintenanceStatuses.Overdue);
    }

    [Fact]
    public async Task Update_NoneToPeriod_WithRecords_DueIsLastRecordPlusPeriod()
    {
        var created = await CreateAsync(null);
        var done = _real.Today.AddMonths(-1);
        await LogAsync(created.Id, done);

        await UpdateAsync(created.Id, 6);

        var read = await ReadAsync(created.Id);
        read.NextDueDate.Should().Be(done.AddMonths(6));
        read.Status.Should().Be(MaintenanceStatuses.UpToDate);
        (await StoredAsync(created.Id)).BaselineDueDate.Should().BeNull();
    }

    [Fact]
    public async Task Update_NoneToPeriod_WithRecords_RefusesALastInterventionChoice()
    {
        var created = await CreateAsync(null);
        await LogAsync(created.Id, Date(2026, 3, 10));

        await FluentActions.Awaiting(() => UpdateAsync(created.Id, 12, last: Older))
            .Should().ThrowAsync<InvalidOperationException>();

        (await StoredAsync(created.Id)).IntervalMonths.Should().BeNull();
    }

    [Fact]
    public async Task Update_NoneToPeriod_Older_IsDueFromTheCreationDay()
    {
        var created = await CreateAsync(null);

        await UpdateAsync(created.Id, 12, last: Older);

        var stored = await StoredAsync(created.Id);
        stored.BaselineDueDate.Should().Be(ParisClock.DateOf(stored.CreatedAt));
    }

    [Fact]
    public async Task Update_NoneToPeriod_MonthChoice_CreatesTheApproximateRecord()
    {
        var created = await CreateAsync(null);

        await UpdateAsync(created.Id, 12, last: new LastInterventionDto(null, LastInterventionKind.Month, 2, 2026));

        var record = await _context.Interventions.SingleAsync(i => i.MaintenanceId == created.Id);
        record.Date.Should().Be(Date(2026, 2, 1));
        record.Notes.Should().Be(MaintenanceFactoryNote);
        (await ReadAsync(created.Id)).NextDueDate.Should().Be(Date(2027, 2, 1));
    }

    private const string MaintenanceFactoryNote = "Date approximative (mois)";

    private static LastInterventionDto OnDay(DateTime day) => new(day, LastInterventionKind.Date, null, null);

    [Fact]
    public async Task Create_DateChoice_CreatesTheRecordOnTheExactDay_WithoutNote_AndNoBaseline()
    {
        var day = _real.Today.AddMonths(-3).AddDays(-4);

        var created = await CreateAsync(12, last: OnDay(day));

        var record = await _context.Interventions.SingleAsync(i => i.MaintenanceId == created.Id);
        record.Date.Should().Be(day);
        record.Notes.Should().BeNull();
        (await StoredAsync(created.Id)).BaselineDueDate.Should().BeNull();
        (await ReadAsync(created.Id)).NextDueDate.Should().Be(day.AddMonths(12));
    }

    [Fact]
    public async Task Create_DateChoice_FixedDate_DueIsTheNextGridOccurrenceAfterTheDay()
    {
        var day = new DateTime(2025, 5, 10, 0, 0, 0, DateTimeKind.Utc); // nearest to the 1 May occurrence, which it covers

        var created = await CreateAsync(1, mode: ScheduleMode.FixedDate, anchorDay: 1, last: OnDay(day));

        (await ReadAsync(created.Id)).NextDueDate.Should().Be(Date(2025, 6, 1));
    }

    [Fact]
    public async Task Create_DateChoice_OldEnough_IsOverdueByTheUsualRule()
    {
        var created = await CreateAsync(12, last: OnDay(Date(2020, 1, 10)));

        var read = await ReadAsync(created.Id);
        read.NextDueDate.Should().Be(Date(2021, 1, 10));
        read.Status.Should().Be(MaintenanceStatuses.Overdue);
    }

    [Fact]
    public async Task Create_DateChoice_Today_IsAccepted()
    {
        var created = await CreateAsync(12, last: OnDay(_real.Today));

        (await _context.Interventions.SingleAsync(i => i.MaintenanceId == created.Id)).Date.Should().Be(_real.Today);
    }

    [Fact]
    public async Task Create_DateChoice_InTheFutureMissingOrBefore1900_IsRefused()
    {
        await FluentActions.Awaiting(() => CreateAsync(12, last: OnDay(_real.Today.AddDays(1))))
            .Should().ThrowAsync<InvalidOperationException>();
        await FluentActions.Awaiting(() => CreateAsync(12, last: new LastInterventionDto(null, LastInterventionKind.Date, null, null)))
            .Should().ThrowAsync<InvalidOperationException>();
        await FluentActions.Awaiting(() => CreateAsync(12, last: OnDay(Date(1899, 12, 31))))
            .Should().ThrowAsync<InvalidOperationException>();
    }

    [Fact]
    public async Task Create_DateChoice_WithoutPeriod_IsRefused()
    {
        await FluentActions.Awaiting(() => CreateAsync(null, last: OnDay(_real.Today.AddDays(-5))))
            .Should().ThrowAsync<InvalidOperationException>();
    }

    [Fact]
    public async Task Update_NoneToPeriod_DateChoice_CreatesTheRecordOnTheExactDay()
    {
        var created = await CreateAsync(null);
        var day = _real.Today.AddDays(-20);

        await UpdateAsync(created.Id, 12, last: OnDay(day));

        var record = await _context.Interventions.SingleAsync(i => i.MaintenanceId == created.Id);
        record.Date.Should().Be(day);
        record.Notes.Should().BeNull();
    }

    [Fact]
    public async Task Update_NoneToFixedDate_Works_FromTheDayOfTheSwitch()
    {
        var created = await CreateAsync(null);

        await UpdateAsync(created.Id, 1, mode: ScheduleMode.FixedDate, anchorDay: 1);

        var read = await ReadAsync(created.Id);
        read.ScheduleMode.Should().Be(ScheduleMode.FixedDate);
        var from = _real.Today.AddDays(30); // « Je ne sais pas »: first occurrence on or after today + 30 days
        read.NextDueDate.Should().Be(from.Day == 1 ? from : new DateTime(from.Year, from.Month, 1, 0, 0, 0, DateTimeKind.Utc).AddMonths(1));
    }

    [Fact]
    public async Task Update_PeriodToPeriod_WithoutLastIntervention_KeepsTheStoredBaseline()
    {
        var created = await CreateAsync(12, last: Older);
        var before = (await StoredAsync(created.Id)).BaselineDueDate;

        await UpdateAsync(created.Id, 6);

        (await StoredAsync(created.Id)).BaselineDueDate.Should().Be(before);
    }

    [Fact]
    public async Task Update_PeriodTypeWithRecords_RefusesALastInterventionChoice()
    {
        var created = await CreateAsync(12);
        await LogAsync(created.Id, Date(2026, 3, 10));

        await FluentActions.Awaiting(() => UpdateAsync(created.Id, default, last: Unknown))
            .Should().ThrowAsync<InvalidOperationException>();
    }

    [Fact]
    public async Task Update_PeriodTypeWithoutRecord_AcceptsALastInterventionChoice()
    {
        var created = await CreateAsync(12);

        await UpdateAsync(created.Id, default, last: Older);

        var stored = await StoredAsync(created.Id);
        stored.BaselineDueDate.Should().Be(ParisClock.DateOf(stored.CreatedAt));
    }

    [Fact]
    public async Task DueDatesAndDashboard_IgnoreNoPeriodTypes()
    {
        var annual = await CreateAsync(12, name: "Chaudière");
        await LogAsync(annual.Id, _real.Today.AddYears(-2));
        await CreateAsync(null, name: "Piles");
        var service = CreateService();

        var upcoming = await service.GetDueDatesAsync(_ownerId);
        var dashboard = await service.GetDashboardAsync(_ownerId);

        upcoming.DueDates.Select(t => t.MaintenanceId).Should().Equal(annual.Id);
        dashboard.TotalCount.Should().Be(1);
        dashboard.ToHandleCount.Should().Be(1);
    }

    [Fact]
    public async Task DeviceAndHouse_WithOnlyNoPeriodTypes_AreNeutral_NotUpToDate()
    {
        await CreateAsync(null, name: "Piles");
        await CreateAsync(null, name: "Ampoule");
        var memberService = new HouseMemberService(_context);

        var device = await new DeviceService(_context, _real, memberService).GetDeviceDetailAsync(_deviceId, _ownerId);
        var house = await new HouseService(_context, _real, memberService).GetHouseDetailAsync(_houseId, _ownerId);

        device!.Status.Should().Be(MaintenanceStatuses.None);
        device.UpToDateCount.Should().Be(0);
        device.OverdueCount.Should().Be(0);
        device.Maintenances.Should().HaveCount(2).And.OnlyContain(t => t.Status == MaintenanceStatuses.None && t.NextDueDate == null);
        house!.Status.Should().Be(MaintenanceStatuses.None);
        house.UpToDateCount.Should().Be(0);
        house.MaintenancesCount.Should().Be(0);
        house.Devices.Single().NextDueDate.Should().BeNull();
        house.Devices.Single().Status.Should().Be(MaintenanceStatuses.None);
    }

    [Fact]
    public async Task Device_WithAnOverdueTypeAndANoPeriodOne_IsOverdue_AndCountsOnlyTheFirst()
    {
        var annual = await CreateAsync(12, name: "Chaudière");
        await LogAsync(annual.Id, _real.Today.AddYears(-2));
        await CreateAsync(null, name: "Piles");
        var memberService = new HouseMemberService(_context);

        var device = await new DeviceService(_context, _real, memberService).GetDeviceDetailAsync(_deviceId, _ownerId);

        device!.Status.Should().Be(MaintenanceStatuses.Overdue);
        device.OverdueCount.Should().Be(1);
        device.UpToDateCount.Should().Be(0);
        device.MaintenancesCount.Should().Be(2);
    }

    #endregion
}
