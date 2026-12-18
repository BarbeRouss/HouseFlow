using FluentAssertions;
using HouseFlow.Application.DTOs;
using HouseFlow.Application.Services;
using HouseFlow.Core.Entities;
using HouseFlow.Infrastructure.Data;
using HouseFlow.UnitTests.Common;
using Microsoft.EntityFrameworkCore;

namespace HouseFlow.UnitTests.Services;

/// <summary>
/// #480 — an intervention is dated at the latest « today », the caller's own day: a browser ahead of UTC may record
/// « today » while it is still yesterday in UTC, and a day after the caller's today is refused.
/// </summary>
public class InterventionDateTests
{
    private static readonly DateOnly Today = new(2026, 6, 15);

    private readonly HouseFlowDbContext _context = new(new DbContextOptionsBuilder<HouseFlowDbContext>()
        .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
        .Options);

    private readonly FixedBusinessDate _business = new(Today);
    private readonly Guid _ownerId = Guid.NewGuid();
    private Guid _maintenanceId;

    private MaintenanceService Service() =>
        new(_context, new MaintenanceCalculatorService(_business), new HouseMemberService(_context));

    private async Task SeedAsync()
    {
        var now = DateTime.UtcNow;
        _context.Users.Add(new User { Id = _ownerId, Email = "owner@example.com", FirstName = "A", LastName = "B", PasswordHash = "x", CreatedAt = now });
        var house = new House { Id = Guid.NewGuid(), Name = "Maison", UserId = _ownerId, CreatedAt = now };
        var device = new Device { Id = Guid.NewGuid(), Name = "Chaudière", Type = "Chaudière Gaz", HouseId = house.Id, CreatedAt = now };
        var type = new Maintenance { Id = Guid.NewGuid(), Name = "Entretien", IntervalMonths = 12, DeviceId = device.Id, CreatedAt = now };
        _maintenanceId = type.Id;
        _context.Houses.Add(house);
        _context.Devices.Add(device);
        _context.Maintenances.Add(type);
        await _context.SaveChangesAsync();
    }

    private Task<InterventionCreatedDto> LogAsync(DateOnly date) =>
        Service().CreateInterventionAsync(_maintenanceId, new CreateInterventionRequestDto(cost: null, date: date, notes: null, provider: null), _ownerId);

    [Fact]
    public async Task Create_OnTodayOfTheCaller_IsAccepted_AndStoredAsThatDay()
    {
        await SeedAsync();

        var created = await LogAsync(Today);

        created.Date.Should().Be(Today);
        (await _context.Interventions.SingleAsync()).Date.Should().Be(Today);
    }

    [Fact]
    public async Task Create_TheDayAfterTheCallersToday_IsRefused()
    {
        await SeedAsync();

        var act = () => LogAsync(Today.AddDays(1));

        (await act.Should().ThrowAsync<InvalidOperationException>()).Which.Message.Should().Contain("future");
        (await _context.Interventions.CountAsync()).Should().Be(0);
    }

    [Fact]
    public async Task Create_TheCallersTodayMovesWithTheirMidnight()
    {
        await SeedAsync();
        var tomorrow = Today.AddDays(1);
        await FluentActions.Awaiting(() => LogAsync(tomorrow)).Should().ThrowAsync<InvalidOperationException>();

        _business.Today = tomorrow; // midnight passes where the caller is

        (await LogAsync(tomorrow)).Date.Should().Be(tomorrow);
    }

    [Fact]
    public async Task Update_ToTheDayAfterToday_IsRefused_AndToTodayAccepted()
    {
        await SeedAsync();
        var created = await LogAsync(Today.AddDays(-30));

        await FluentActions.Awaiting(() => Service().UpdateInterventionAsync(created.Id,
                new UpdateInterventionRequestDto(Today.AddDays(1), null, null, null), _ownerId))
            .Should().ThrowAsync<InvalidOperationException>();

        var updated = await Service().UpdateInterventionAsync(created.Id, new UpdateInterventionRequestDto(Today, null, null, null), _ownerId);

        updated!.Date.Should().Be(Today);
    }
}
