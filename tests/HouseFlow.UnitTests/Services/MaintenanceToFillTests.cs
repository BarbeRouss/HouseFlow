using FluentAssertions;
using HouseFlow.Application.Common;
using HouseFlow.Application.Services;
using HouseFlow.Core.Entities;
using HouseFlow.Infrastructure.Data;
using HouseFlow.UnitTests.Common;
using Microsoft.EntityFrameworkCore;

namespace HouseFlow.UnitTests.Services;

/// <summary>
/// #481 — P07 « À renseigner » list (<c>DashboardDto.ToFill</c>): a period, <c>AfterLastTime</c>, no intervention. Left out of the
/// tasks and of every counter; « Sans période », fixed-date and recorded types are not in it.
/// </summary>
public class MaintenanceToFillTests
{
    private readonly HouseFlowDbContext _context = new(new DbContextOptionsBuilder<HouseFlowDbContext>()
        .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
        .Options);

    private readonly MaintenanceCalculatorService _calculator = new(new FixedBusinessDate(DateOnly.FromDateTime(DateTime.UtcNow)));
    private readonly Guid _ownerId = Guid.NewGuid();

    private MaintenanceService CreateService() => new(_context, _calculator, new HouseMemberService(_context));

    private async Task<Guid> SeedDeviceAsync(string houseName = "Maison", string deviceName = "Chaudière")
    {
        if (!await _context.Users.AnyAsync(u => u.Id == _ownerId))
            _context.Users.Add(new User { Id = _ownerId, Email = "owner@example.com", FirstName = "A", LastName = "B", PasswordHash = "x", CreatedAt = DateTime.UtcNow });
        var house = new House { Id = Guid.NewGuid(), Name = houseName, UserId = _ownerId, CreatedAt = DateTime.UtcNow };
        var device = new Device { Id = Guid.NewGuid(), Name = deviceName, Type = "Chaudière Gaz", HouseId = house.Id, CreatedAt = DateTime.UtcNow };
        _context.Houses.Add(house);
        _context.Devices.Add(device);
        await _context.SaveChangesAsync();
        return device.Id;
    }

    private async Task<Guid> AddTypeAsync(Guid deviceId, string name, int? intervalMonths = 12,
        ScheduleMode mode = ScheduleMode.AfterLastTime, DateOnly? last = null)
    {
        var type = new Maintenance
        {
            Id = Guid.NewGuid(), DeviceId = deviceId, Name = name, IntervalMonths = intervalMonths, ScheduleMode = mode,
            AnchorDay = mode == ScheduleMode.FixedDate ? 1 : null, AnchorMonth = mode == ScheduleMode.FixedDate ? 10 : null,
            CreatedAt = DateTime.UtcNow
        };
        _context.Maintenances.Add(type);
        if (last is not null)
            _context.Interventions.Add(new Intervention { Id = Guid.NewGuid(), MaintenanceId = type.Id, Date = last.Value, CreatedAt = DateTime.UtcNow });
        await _context.SaveChangesAsync();
        return type.Id;
    }

    [Fact]
    public async Task ToFill_ListsOnlyAPeriodWithoutAnyIntervention_AfterLastTime()
    {
        var device = await SeedDeviceAsync();
        await AddTypeAsync(device, "Sans intervention");
        await AddTypeAsync(device, "Sans période", intervalMonths: null);
        await AddTypeAsync(device, "Date fixe", mode: ScheduleMode.FixedDate);
        await AddTypeAsync(device, "Renseigné", last: _calculator.Today.AddMonths(-1));

        var dashboard = await CreateService().GetDashboardAsync(_ownerId);

        var row = dashboard.ToFill.Should().ContainSingle().Which;
        row.MaintenanceName.Should().Be("Sans intervention");
        row.NextDueDate.Should().BeNull();
        row.Status.Should().Be(MaintenanceStatuses.ToFill);
        row.DaysUntilDue.Should().BeNull();
        row.IntervalMonths.Should().Be(12);
        row.CanLogInterventions.Should().BeTrue();
    }

    [Fact]
    public async Task ToFill_StaysOutOfTasksAndEveryCounter()
    {
        var device = await SeedDeviceAsync();
        await AddTypeAsync(device, "En retard", last: _calculator.Today.AddYears(-3));
        await AddTypeAsync(device, "À jour", last: _calculator.Today.AddMonths(-1));
        var before = await CreateService().GetDashboardAsync(_ownerId);

        await AddTypeAsync(device, "À renseigner 1");
        await AddTypeAsync(device, "À renseigner 2");
        var after = await CreateService().GetDashboardAsync(_ownerId);

        after.ToFill.Should().HaveCount(2);
        before.ToFill.Should().BeEmpty();
        after.Tasks.Select(t => t.MaintenanceName).Should().Equal(before.Tasks.Select(t => t.MaintenanceName));
        after.ToHandleCount.Should().Be(before.ToHandleCount);
        after.OverdueCount.Should().Be(before.OverdueCount);
        after.PendingCount.Should().Be(before.PendingCount);
        after.UpToDateCount.Should().Be(before.UpToDateCount);
        before.TotalCount.Should().Be(2);
        after.TotalCount.Should().Be(4, "the total counts every maintenance, « À renseigner » included");
        after.ToFillCount.Should().Be(2);
        after.NoPeriodCount.Should().Be(0);
        after.Status.Should().Be(MaintenanceStatuses.Overdue);
        after.NextTask!.MaintenanceName.Should().Be("À jour");
    }

    [Fact]
    public async Task ToFill_IsSortedByHouseThenDeviceThenName_IgnoringCase()
    {
        var bDevice = await SeedDeviceAsync("Zèbre", "Poêle");
        var aDevice2 = await SeedDeviceAsync("Alpha", "Volets");
        var aDevice1 = await SeedDeviceAsync("Alpha", "Chaudière");
        await AddTypeAsync(bDevice, "Ramonage");
        await AddTypeAsync(aDevice2, "Graissage");
        await AddTypeAsync(aDevice1, "vidange");
        await AddTypeAsync(aDevice1, "Contrôle");

        var dashboard = await CreateService().GetDashboardAsync(_ownerId);

        dashboard.ToFill.Select(t => t.MaintenanceName).Should().Equal("Contrôle", "vidange", "Graissage", "Ramonage");
    }

    [Fact]
    public async Task ToFill_LeavesTheRowOnceAnInterventionIsRecorded_AndItsDueDateIsComputed()
    {
        var device = await SeedDeviceAsync();
        var typeId = await AddTypeAsync(device, "Entretien");
        var service = CreateService();
        (await service.GetDashboardAsync(_ownerId)).ToFill.Should().ContainSingle();

        _context.Interventions.Add(new Intervention { Id = Guid.NewGuid(), MaintenanceId = typeId, Date = _calculator.Today.AddMonths(-1), CreatedAt = DateTime.UtcNow });
        await _context.SaveChangesAsync();

        var dashboard = await service.GetDashboardAsync(_ownerId);
        dashboard.ToFill.Should().BeEmpty();
        dashboard.TotalCount.Should().Be(1);
        dashboard.NextTask!.NextDueDate.Should().NotBeNull();
    }

    [Fact]
    public async Task ToFill_NeverShowsAnotherUsersHouses_AndThe_DueDatesList_IgnoresIt()
    {
        var device = await SeedDeviceAsync();
        await AddTypeAsync(device, "Entretien");

        var other = await CreateService().GetDashboardAsync(Guid.NewGuid());
        var dueDates = await CreateService().GetDueDatesAsync(_ownerId);

        other.ToFill.Should().BeEmpty();
        dueDates.DueDates.Should().BeEmpty();
    }
}
