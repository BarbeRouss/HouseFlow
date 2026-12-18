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
/// #420 — « Sans période » (<see cref="Periodicity.None"/>): no due date, no status, left out of every aggregate;
/// switching between a period and no period. HTTP-level rules (400 bodies, export) are in the integration tests.
/// </summary>
public class MaintenanceNoPeriodTests
{
    // 2026-06-15 10:00 UTC = 12:00 in Paris.
    private static readonly FixedTimeProvider Clock = new(new DateTimeOffset(2026, 6, 15, 10, 0, 0, TimeSpan.Zero));
    private readonly MaintenanceCalculatorService _sut = new(Clock);

    // The services stamp CreatedAt / baselines with the system clock: their tests use the system clock too.
    private readonly MaintenanceCalculatorService _real = new();

    private static readonly LastMaintenanceDto Older = new(null, LastMaintenanceKind.Older, null, null);
    private static readonly LastMaintenanceDto Unknown = new(null, LastMaintenanceKind.Unknown, null, null);

    private static DateTime Date(int y, int m, int d) => new(y, m, d, 0, 0, 0, DateTimeKind.Utc);

    private static MaintenanceTypeSnapshot Snapshot(
        Periodicity periodicity, DateTime? last = null, DateTime? baseline = null, string name = "Type") =>
        new(Guid.NewGuid(), name, periodicity, null, null, ScheduleMode.AfterLastTime, null, null, null, Guid.NewGuid(),
            Date(2026, 1, 1), baseline, last);

    #region Schedule

    [Fact]
    public void Schedule_HasPeriod_IsFalseOnlyForNone()
    {
        foreach (var periodicity in Enum.GetValues<Periodicity>())
            new MaintenanceSchedule(periodicity, null, null).HasPeriod.Should().Be(periodicity != Periodicity.None);
    }

    [Fact]
    public void Schedule_None_HasNoDueDate_NeverFallingBackToAYear()
    {
        var schedule = new MaintenanceSchedule(Periodicity.None, null, null);

        var next = () => schedule.NextDue(Date(2026, 3, 1));
        var window = () => schedule.PeriodDaysAfter(Date(2026, 3, 1));
        var noHistory = () => schedule.NoHistoryDue(Date(2026, 3, 1), Date(2026, 1, 1));

        next.Should().Throw<InvalidOperationException>();
        window.Should().Throw<InvalidOperationException>();
        noHistory.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void Validate_None_AcceptsABareSchedule()
    {
        var validate = () => MaintenanceSchedule.Validate(Periodicity.None, null, null, ScheduleMode.AfterLastTime, null, null);

        validate.Should().NotThrow();
    }

    [Theory]
    [InlineData(null, 6, ScheduleMode.AfterLastTime, null, null)]   // customMonths
    [InlineData(30, null, ScheduleMode.AfterLastTime, null, null)]  // customDays
    [InlineData(null, null, ScheduleMode.FixedDate, 1, null)]       // fixed date
    [InlineData(null, null, ScheduleMode.FixedDate, null, null)]    // fixed date, no anchor
    [InlineData(null, null, ScheduleMode.AfterLastTime, 1, null)]   // anchor day
    [InlineData(null, null, ScheduleMode.AfterLastTime, null, 10)]  // anchor month
    public void Validate_None_RefusesWhatBelongsToAPeriod(int? days, int? months, ScheduleMode mode, int? anchorDay, int? anchorMonth)
    {
        var validate = () => MaintenanceSchedule.Validate(Periodicity.None, days, months, mode, anchorDay, anchorMonth);

        validate.Should().Throw<InvalidOperationException>();
    }

    #endregion

    #region Calculator

    [Fact]
    public void CalculateMaintenanceTypeWithStatus_None_HasNeutralStatusAndNoDueDate_ButKeepsTheLastRecord()
    {
        var result = _sut.CalculateMaintenanceTypeWithStatus(Snapshot(Periodicity.None, last: Date(2024, 1, 10)));

        result.Status.Should().Be(MaintenanceStatuses.None);
        result.NextDueDate.Should().BeNull();
        result.LastMaintenanceDate.Should().Be(Date(2024, 1, 10)); // however old: never « En retard »
    }

    [Fact]
    public void CalculateMaintenanceTypeWithStatus_None_WithoutRecord_IsNeutralToo()
    {
        var result = _sut.CalculateMaintenanceTypeWithStatus(Snapshot(Periodicity.None));

        result.Status.Should().Be(MaintenanceStatuses.None);
        result.NextDueDate.Should().BeNull();
        result.LastMaintenanceDate.Should().BeNull();
    }

    [Fact]
    public void CalculateNextDueDate_None_Throws()
    {
        var next = () => _sut.CalculateNextDueDate(Snapshot(Periodicity.None, last: Date(2026, 1, 1)));

        next.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void CalculateNextDueDate_FromAPeriodicityAndADate_NoneThrows()
    {
        var next = () => _sut.CalculateNextDueDate(Date(2026, 1, 1), Periodicity.None, null);

        next.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void Summarize_IgnoresNoPeriodTypes_NeitherInTheTotalNorInTheScore()
    {
        var overdue = Snapshot(Periodicity.Annual, last: Date(2024, 1, 1));
        var upToDate = Snapshot(Periodicity.Annual, last: Date(2026, 5, 1));
        var none = Snapshot(Periodicity.None, last: Date(2026, 6, 1));
        var neverRecorded = Snapshot(Periodicity.None);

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
        var summary = _sut.Summarize(new[] { Snapshot(Periodicity.None, last: Date(2026, 6, 1)), Snapshot(Periodicity.None) });

        summary.Total.Should().Be(0);
        summary.UpToDate.Should().Be(0);
        summary.Overdue.Should().Be(0);
        summary.Status.Should().Be(MaintenanceStatuses.None);
    }

    [Fact]
    public void Summarize_UpToDateTypeNextToANoPeriodOne_StaysUpToDate()
    {
        var summary = _sut.Summarize(new[] { Snapshot(Periodicity.Annual, last: Date(2026, 5, 1)), Snapshot(Periodicity.None) });

        summary.Status.Should().Be(MaintenanceStatuses.UpToDate);
        summary.Total.Should().Be(1);
        summary.Score.Should().Be(100);
    }

    [Fact]
    public void MostUrgent_ExcludesNoPeriodTypes()
    {
        var annual = Snapshot(Periodicity.Annual, last: Date(2026, 5, 1), name: "Chaudière");

        _sut.MostUrgent(new[] { Snapshot(Periodicity.None, name: "Piles"), annual })!.Name.Should().Be("Chaudière");
        _sut.MostUrgent(new[] { Snapshot(Periodicity.None), Snapshot(Periodicity.None, last: Date(2026, 6, 1)) }).Should().BeNull();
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

    private async Task<MaintenanceTypeDto> CreateAsync(
        Periodicity periodicity, string name = "Piles", int? customMonths = null, ScheduleMode? mode = null,
        int? anchorDay = null, int? anchorMonth = null, LastMaintenanceDto? last = null)
    {
        if (_deviceId == Guid.Empty) await SeedDeviceAsync();
        return await CreateService().CreateMaintenanceTypeAsync(_deviceId,
            new CreateMaintenanceTypeRequestDto(name, periodicity, null, customMonths, last, mode, anchorDay, anchorMonth), _ownerId);
    }

    private async Task<MaintenanceTypeDto?> UpdateAsync(
        Guid typeId, Periodicity? periodicity, int? customMonths = null, ScheduleMode? mode = null,
        int? anchorDay = null, int? anchorMonth = null, LastMaintenanceDto? last = null) =>
        await CreateService().UpdateMaintenanceTypeAsync(typeId,
            new UpdateMaintenanceTypeRequestDto(Name: null, Periodicity: periodicity, CustomDays: null, CustomMonths: customMonths,
                ScheduleMode: mode, AnchorDay: anchorDay, AnchorMonth: anchorMonth, LastMaintenance: last), _ownerId);

    private Task<MaintenanceType> StoredAsync(Guid typeId) => _context.MaintenanceTypes.AsNoTracking().SingleAsync(t => t.Id == typeId);

    private async Task<MaintenanceTypeWithStatusDto> ReadAsync(Guid typeId) =>
        (await CreateService().GetDeviceMaintenanceTypesAsync(_deviceId, _ownerId)).Single(t => t.Id == typeId);

    private async Task LogAsync(Guid typeId, DateTime date) =>
        await CreateService().LogMaintenanceAsync(typeId, new LogMaintenanceRequestDto(date: date, cost: null, provider: null, notes: null), _ownerId);

    [Fact]
    public async Task Create_None_StoresNoBaseline_NoRecord_AndReadsBackWithoutDueDate()
    {
        var created = await CreateAsync(Periodicity.None);

        created.Periodicity.Should().Be(Periodicity.None);
        created.ScheduleMode.Should().Be(ScheduleMode.AfterLastTime);
        var stored = await StoredAsync(created.Id);
        stored.BaselineDueDate.Should().BeNull();
        (await _context.MaintenanceInstances.CountAsync()).Should().Be(0);

        var read = await ReadAsync(created.Id);
        read.Status.Should().Be(MaintenanceStatuses.None);
        read.NextDueDate.Should().BeNull();
        read.LastMaintenanceDate.Should().BeNull();
    }

    [Fact]
    public async Task Create_None_Refuses_WhatBelongsToAPeriod()
    {
        (await FluentActions.Awaiting(() => CreateAsync(Periodicity.None, customMonths: 6)).Should().ThrowAsync<InvalidOperationException>()).Which.Message.Should().Contain("None");
        await FluentActions.Awaiting(() => CreateAsync(Periodicity.None, mode: ScheduleMode.FixedDate, anchorDay: 1)).Should().ThrowAsync<InvalidOperationException>();
        await FluentActions.Awaiting(() => CreateAsync(Periodicity.None, anchorDay: 1)).Should().ThrowAsync<InvalidOperationException>();
        await FluentActions.Awaiting(() => CreateAsync(Periodicity.None, last: Older)).Should().ThrowAsync<InvalidOperationException>();
        (await _context.MaintenanceTypes.CountAsync()).Should().Be(0);
    }

    [Fact]
    public async Task Create_None_ToleratesTheDefaultUnknownChoice()
    {
        var created = await CreateAsync(Periodicity.None, last: Unknown);

        (await StoredAsync(created.Id)).BaselineDueDate.Should().BeNull();
    }

    [Fact]
    public async Task LogMaintenance_OnANoPeriodType_ShowsAsTheLastRecord_StillWithoutStatus()
    {
        var created = await CreateAsync(Periodicity.None);

        await LogAsync(created.Id, Date(2026, 6, 1));

        var read = await ReadAsync(created.Id);
        read.LastMaintenanceDate.Should().Be(Date(2026, 6, 1));
        read.Status.Should().Be(MaintenanceStatuses.None);
        read.NextDueDate.Should().BeNull();
    }

    [Fact]
    public async Task Update_PeriodToNone_ResetsModeAnchorIntervalAndBaseline_KeepsTheHistory()
    {
        var created = await CreateAsync(Periodicity.Annual, mode: ScheduleMode.FixedDate, anchorDay: 1, anchorMonth: 10);
        await LogAsync(created.Id, Date(2026, 5, 1));

        var updated = await UpdateAsync(created.Id, Periodicity.None);

        updated!.Periodicity.Should().Be(Periodicity.None);
        var stored = await StoredAsync(created.Id);
        stored.ScheduleMode.Should().Be(ScheduleMode.AfterLastTime);
        stored.AnchorDay.Should().BeNull();
        stored.AnchorMonth.Should().BeNull();
        stored.CustomDays.Should().BeNull();
        stored.CustomMonths.Should().BeNull();
        stored.BaselineDueDate.Should().BeNull();
        (await _context.MaintenanceInstances.CountAsync(i => i.MaintenanceTypeId == created.Id)).Should().Be(1);
        var read = await ReadAsync(created.Id);
        read.Status.Should().Be(MaintenanceStatuses.None);
        read.NextDueDate.Should().BeNull();
        read.LastMaintenanceDate.Should().Be(Date(2026, 5, 1));
    }

    [Fact]
    public async Task Update_CustomToNone_ClearsTheInterval()
    {
        var created = await CreateAsync(Periodicity.Custom, customMonths: 18);

        await UpdateAsync(created.Id, Periodicity.None);

        var stored = await StoredAsync(created.Id);
        stored.CustomMonths.Should().BeNull();
        stored.Periodicity.Should().Be(Periodicity.None);
    }

    [Fact]
    public async Task Update_ToNone_Refuses_WhatBelongsToAPeriod_AndStoresNothing()
    {
        var created = await CreateAsync(Periodicity.Annual);

        await FluentActions.Awaiting(() => UpdateAsync(created.Id, Periodicity.None, customMonths: 6)).Should().ThrowAsync<InvalidOperationException>();
        await FluentActions.Awaiting(() => UpdateAsync(created.Id, Periodicity.None, mode: ScheduleMode.FixedDate, anchorDay: 1)).Should().ThrowAsync<InvalidOperationException>();
        await FluentActions.Awaiting(() => UpdateAsync(created.Id, Periodicity.None, anchorDay: 3)).Should().ThrowAsync<InvalidOperationException>();
        await FluentActions.Awaiting(() => UpdateAsync(created.Id, Periodicity.None, last: Older)).Should().ThrowAsync<InvalidOperationException>();

        (await StoredAsync(created.Id)).Periodicity.Should().Be(Periodicity.Annual);
    }

    [Fact]
    public async Task Update_OnANoPeriodType_WithoutPeriodicity_StaysNone_AndRefusesAnAnchor()
    {
        var created = await CreateAsync(Periodicity.None);

        var renamed = await CreateService().UpdateMaintenanceTypeAsync(created.Id,
            new UpdateMaintenanceTypeRequestDto(Name: "Piles de la télécommande", Periodicity: null, CustomDays: null), _ownerId);

        renamed!.Periodicity.Should().Be(Periodicity.None);
        renamed.Name.Should().Be("Piles de la télécommande");
        await FluentActions.Awaiting(() => CreateService().UpdateMaintenanceTypeAsync(created.Id,
            new UpdateMaintenanceTypeRequestDto(Name: null, Periodicity: null, CustomDays: null, AnchorDay: 1), _ownerId))
            .Should().ThrowAsync<InvalidOperationException>();
    }

    [Fact]
    public async Task Update_NoneToPeriod_WithoutRecord_DefaultsToIDontKnow_FromTheDayOfTheSwitch()
    {
        var created = await CreateAsync(Periodicity.None);

        await UpdateAsync(created.Id, Periodicity.Annual);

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
        var created = await CreateAsync(Periodicity.None);
        var done = _real.Today.AddMonths(-1);
        await LogAsync(created.Id, done);

        await UpdateAsync(created.Id, Periodicity.Semestrial);

        var read = await ReadAsync(created.Id);
        read.NextDueDate.Should().Be(done.AddMonths(6));
        read.Status.Should().Be(MaintenanceStatuses.UpToDate);
        (await StoredAsync(created.Id)).BaselineDueDate.Should().BeNull();
    }

    [Fact]
    public async Task Update_NoneToPeriod_WithRecords_RefusesALastMaintenanceChoice()
    {
        var created = await CreateAsync(Periodicity.None);
        await LogAsync(created.Id, Date(2026, 3, 10));

        await FluentActions.Awaiting(() => UpdateAsync(created.Id, Periodicity.Annual, last: Older))
            .Should().ThrowAsync<InvalidOperationException>();

        (await StoredAsync(created.Id)).Periodicity.Should().Be(Periodicity.None);
    }

    [Fact]
    public async Task Update_NoneToPeriod_Older_IsDueFromTheCreationDay()
    {
        var created = await CreateAsync(Periodicity.None);

        await UpdateAsync(created.Id, Periodicity.Annual, last: Older);

        var stored = await StoredAsync(created.Id);
        stored.BaselineDueDate.Should().Be(ParisClock.DateOf(stored.CreatedAt));
    }

    [Fact]
    public async Task Update_NoneToPeriod_MonthChoice_CreatesTheApproximateRecord()
    {
        var created = await CreateAsync(Periodicity.None);

        await UpdateAsync(created.Id, Periodicity.Annual, last: new LastMaintenanceDto(null, LastMaintenanceKind.Month, 2, 2026));

        var record = await _context.MaintenanceInstances.SingleAsync(i => i.MaintenanceTypeId == created.Id);
        record.Date.Should().Be(Date(2026, 2, 1));
        record.Notes.Should().Be(MaintenanceTypeFactoryNote);
        (await ReadAsync(created.Id)).NextDueDate.Should().Be(Date(2027, 2, 1));
    }

    private const string MaintenanceTypeFactoryNote = "Date approximative (mois)";

    private static LastMaintenanceDto OnDay(DateTime day) => new(day, LastMaintenanceKind.Date, null, null);

    [Fact]
    public async Task Create_DateChoice_CreatesTheRecordOnTheExactDay_WithoutNote_AndNoBaseline()
    {
        var day = _real.Today.AddMonths(-3).AddDays(-4);

        var created = await CreateAsync(Periodicity.Annual, last: OnDay(day));

        var record = await _context.MaintenanceInstances.SingleAsync(i => i.MaintenanceTypeId == created.Id);
        record.Date.Should().Be(day);
        record.Notes.Should().BeNull();
        (await StoredAsync(created.Id)).BaselineDueDate.Should().BeNull();
        (await ReadAsync(created.Id)).NextDueDate.Should().Be(day.AddMonths(12));
    }

    [Fact]
    public async Task Create_DateChoice_FixedDate_DueIsTheNextGridOccurrenceAfterTheDay()
    {
        var day = new DateTime(2025, 5, 10, 0, 0, 0, DateTimeKind.Utc); // nearest to the 1 May occurrence, which it covers

        var created = await CreateAsync(Periodicity.Monthly, mode: ScheduleMode.FixedDate, anchorDay: 1, last: OnDay(day));

        (await ReadAsync(created.Id)).NextDueDate.Should().Be(Date(2025, 6, 1));
    }

    [Fact]
    public async Task Create_DateChoice_OldEnough_IsOverdueByTheUsualRule()
    {
        var created = await CreateAsync(Periodicity.Annual, last: OnDay(Date(2020, 1, 10)));

        var read = await ReadAsync(created.Id);
        read.NextDueDate.Should().Be(Date(2021, 1, 10));
        read.Status.Should().Be(MaintenanceStatuses.Overdue);
    }

    [Fact]
    public async Task Create_DateChoice_Today_IsAccepted()
    {
        var created = await CreateAsync(Periodicity.Annual, last: OnDay(_real.Today));

        (await _context.MaintenanceInstances.SingleAsync(i => i.MaintenanceTypeId == created.Id)).Date.Should().Be(_real.Today);
    }

    [Fact]
    public async Task Create_DateChoice_InTheFutureMissingOrBefore1900_IsRefused()
    {
        await FluentActions.Awaiting(() => CreateAsync(Periodicity.Annual, last: OnDay(_real.Today.AddDays(1))))
            .Should().ThrowAsync<InvalidOperationException>();
        await FluentActions.Awaiting(() => CreateAsync(Periodicity.Annual, last: new LastMaintenanceDto(null, LastMaintenanceKind.Date, null, null)))
            .Should().ThrowAsync<InvalidOperationException>();
        await FluentActions.Awaiting(() => CreateAsync(Periodicity.Annual, last: OnDay(Date(1899, 12, 31))))
            .Should().ThrowAsync<InvalidOperationException>();
    }

    [Fact]
    public async Task Create_DateChoice_WithoutPeriod_IsRefused()
    {
        await FluentActions.Awaiting(() => CreateAsync(Periodicity.None, last: OnDay(_real.Today.AddDays(-5))))
            .Should().ThrowAsync<InvalidOperationException>();
    }

    [Fact]
    public async Task Update_NoneToPeriod_DateChoice_CreatesTheRecordOnTheExactDay()
    {
        var created = await CreateAsync(Periodicity.None);
        var day = _real.Today.AddDays(-20);

        await UpdateAsync(created.Id, Periodicity.Annual, last: OnDay(day));

        var record = await _context.MaintenanceInstances.SingleAsync(i => i.MaintenanceTypeId == created.Id);
        record.Date.Should().Be(day);
        record.Notes.Should().BeNull();
    }

    [Fact]
    public async Task Update_NoneToFixedDate_Works_FromTheDayOfTheSwitch()
    {
        var created = await CreateAsync(Periodicity.None);

        await UpdateAsync(created.Id, Periodicity.Monthly, mode: ScheduleMode.FixedDate, anchorDay: 1);

        var read = await ReadAsync(created.Id);
        read.ScheduleMode.Should().Be(ScheduleMode.FixedDate);
        var from = _real.Today.AddDays(30); // « Je ne sais pas »: first occurrence on or after today + 30 days
        read.NextDueDate.Should().Be(from.Day == 1 ? from : new DateTime(from.Year, from.Month, 1, 0, 0, 0, DateTimeKind.Utc).AddMonths(1));
    }

    [Fact]
    public async Task Update_PeriodToPeriod_WithoutLastMaintenance_KeepsTheStoredBaseline()
    {
        var created = await CreateAsync(Periodicity.Annual, last: Older);
        var before = (await StoredAsync(created.Id)).BaselineDueDate;

        await UpdateAsync(created.Id, Periodicity.Semestrial);

        (await StoredAsync(created.Id)).BaselineDueDate.Should().Be(before);
    }

    [Fact]
    public async Task Update_PeriodTypeWithRecords_RefusesALastMaintenanceChoice()
    {
        var created = await CreateAsync(Periodicity.Annual);
        await LogAsync(created.Id, Date(2026, 3, 10));

        await FluentActions.Awaiting(() => UpdateAsync(created.Id, null, last: Unknown))
            .Should().ThrowAsync<InvalidOperationException>();
    }

    [Fact]
    public async Task Update_PeriodTypeWithoutRecord_AcceptsALastMaintenanceChoice()
    {
        var created = await CreateAsync(Periodicity.Annual);

        await UpdateAsync(created.Id, null, last: Older);

        var stored = await StoredAsync(created.Id);
        stored.BaselineDueDate.Should().Be(ParisClock.DateOf(stored.CreatedAt));
    }

    [Fact]
    public async Task UpcomingTasksAndDashboard_IgnoreNoPeriodTypes()
    {
        var annual = await CreateAsync(Periodicity.Annual, name: "Chaudière");
        await LogAsync(annual.Id, _real.Today.AddYears(-2));
        await CreateAsync(Periodicity.None, name: "Piles");
        var service = CreateService();

        var upcoming = await service.GetUpcomingTasksAsync(_ownerId);
        var dashboard = await service.GetDashboardAsync(_ownerId);

        upcoming.Tasks.Select(t => t.MaintenanceTypeId).Should().Equal(annual.Id);
        dashboard.TotalCount.Should().Be(1);
        dashboard.ToHandleCount.Should().Be(1);
    }

    [Fact]
    public async Task DeviceAndHouse_WithOnlyNoPeriodTypes_AreNeutral_NotUpToDate()
    {
        await CreateAsync(Periodicity.None, name: "Piles");
        await CreateAsync(Periodicity.None, name: "Ampoule");
        var memberService = new HouseMemberService(_context);

        var device = await new DeviceService(_context, _real, memberService).GetDeviceDetailAsync(_deviceId, _ownerId);
        var house = await new HouseService(_context, _real, memberService).GetHouseDetailAsync(_houseId, _ownerId);

        device!.Status.Should().Be(MaintenanceStatuses.None);
        device.UpToDateCount.Should().Be(0);
        device.OverdueCount.Should().Be(0);
        device.MaintenanceTypes.Should().HaveCount(2).And.OnlyContain(t => t.Status == MaintenanceStatuses.None && t.NextDueDate == null);
        house!.Status.Should().Be(MaintenanceStatuses.None);
        house.UpToDateCount.Should().Be(0);
        house.MaintenanceTypesCount.Should().Be(0);
        house.Devices.Single().NextDueDate.Should().BeNull();
        house.Devices.Single().Status.Should().Be(MaintenanceStatuses.None);
    }

    [Fact]
    public async Task Device_WithAnOverdueTypeAndANoPeriodOne_IsOverdue_AndCountsOnlyTheFirst()
    {
        var annual = await CreateAsync(Periodicity.Annual, name: "Chaudière");
        await LogAsync(annual.Id, _real.Today.AddYears(-2));
        await CreateAsync(Periodicity.None, name: "Piles");
        var memberService = new HouseMemberService(_context);

        var device = await new DeviceService(_context, _real, memberService).GetDeviceDetailAsync(_deviceId, _ownerId);

        device!.Status.Should().Be(MaintenanceStatuses.Overdue);
        device.OverdueCount.Should().Be(1);
        device.UpToDateCount.Should().Be(0);
        device.MaintenanceTypesCount.Should().Be(2);
    }

    #endregion
}
