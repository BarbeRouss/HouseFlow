using FluentAssertions;
using HouseFlow.Application.Common;
using HouseFlow.Application.DTOs;
using HouseFlow.Application.Services;
using HouseFlow.Core.Entities;
using HouseFlow.Infrastructure.Data;
using HouseFlow.UnitTests.Common;
using Microsoft.EntityFrameworkCore;

namespace HouseFlow.UnitTests.Services;

/// <summary>
/// #416 — memo of a maintenance type: storage rules (trim, blank = none), partial update semantics
/// (null = unchanged, blank = cleared) and propagation to the status DTO. HTTP-level rules (400 at 2001
/// characters, 403 for tenant / reader, every endpoint) are covered by the integration tests.
/// </summary>
public class MaintenanceNotesTests
{
    private readonly HouseFlowDbContext _context = new(new DbContextOptionsBuilder<HouseFlowDbContext>()
        .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
        .Options);

    private readonly Guid _ownerId = Guid.NewGuid();
    private Guid _deviceId;

    private MaintenanceService CreateService() =>
        new(_context, new MaintenanceCalculatorService(new FixedBusinessDate(DateOnly.FromDateTime(DateTime.UtcNow))), new HouseMemberService(_context));

    /// <summary>The device's maintenances as the API lists them: <c>GET /devices/{id}</c> (#524).</summary>
    private async Task<IEnumerable<MaintenanceWithStatusDto>> ListMaintenancesAsync() =>
        (await new DeviceService(_context, new MaintenanceCalculatorService(new FixedBusinessDate(DateOnly.FromDateTime(DateTime.UtcNow))), new HouseMemberService(_context))
            .GetDeviceDetailAsync(_deviceId, _ownerId))!.Maintenances;

    private async Task SeedDeviceAsync()
    {
        _context.Users.Add(new User { Id = _ownerId, Email = "owner@example.com", FirstName = "A", LastName = "B", PasswordHash = "x", CreatedAt = DateTime.UtcNow });
        var house = new House { Id = Guid.NewGuid(), Name = "Maison", UserId = _ownerId, CreatedAt = DateTime.UtcNow };
        _context.Houses.Add(house);
        _deviceId = Guid.NewGuid();
        _context.Devices.Add(new Device { Id = _deviceId, Name = "Poêle", Type = "Poêle à Bois", HouseId = house.Id, CreatedAt = DateTime.UtcNow });
        await _context.SaveChangesAsync();
    }

    private async Task<MaintenanceDto> CreateAsync(string? notes)
    {
        await SeedDeviceAsync();
        return await CreateService().CreateMaintenanceAsync(_deviceId,
            new CreateMaintenanceRequestDto("Ramonage", 12, Notes: notes), _ownerId);
    }

    private Task<MaintenanceDto?> UpdateAsync(Guid maintenanceId, string? notes) =>
        CreateService().UpdateMaintenanceAsync(maintenanceId,
            new UpdateMaintenanceRequestDto(Name: null, Notes: notes), _ownerId);

    private Task<string?> StoredAsync(Guid maintenanceId) =>
        _context.Maintenances.Where(t => t.Id == maintenanceId).Select(t => t.Notes).SingleAsync();

    [Fact]
    public async Task Create_WithoutMemo_StoresNull()
    {
        var type = await CreateAsync(null);

        type.Notes.Should().BeNull();
        (await StoredAsync(type.Id)).Should().BeNull();
    }

    [Fact]
    public async Task Create_TrimsTheMemo_AndKeepsInnerLineBreaks()
    {
        var type = await CreateAsync("  Acheter un filtre\nDemander le ramonage \n");

        type.Notes.Should().Be("Acheter un filtre\nDemander le ramonage");
        (await StoredAsync(type.Id)).Should().Be("Acheter un filtre\nDemander le ramonage");
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("\n\t ")]
    public async Task Create_WithBlankMemo_StoresNull(string blank)
    {
        var type = await CreateAsync(blank);

        (await StoredAsync(type.Id)).Should().BeNull();
    }

    [Fact]
    public async Task Update_AddsThenModifiesTheMemo()
    {
        var type = await CreateAsync(null);

        (await UpdateAsync(type.Id, " Racheter un filtre "))!.Notes.Should().Be("Racheter un filtre");
        (await UpdateAsync(type.Id, "Racheter deux filtres"))!.Notes.Should().Be("Racheter deux filtres");
        (await StoredAsync(type.Id)).Should().Be("Racheter deux filtres");
    }

    [Fact]
    public async Task Update_WithoutNotes_LeavesTheMemoUnchanged()
    {
        var type = await CreateAsync("À garder");

        var updated = await CreateService().UpdateMaintenanceAsync(type.Id,
            new UpdateMaintenanceRequestDto(Name: "Ramonage annuel"), _ownerId);

        updated!.Name.Should().Be("Ramonage annuel");
        updated.Notes.Should().Be("À garder");
        (await StoredAsync(type.Id)).Should().Be("À garder");
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Update_WithEmptyOrBlankNotes_ClearsTheMemo(string blank)
    {
        var type = await CreateAsync("À effacer");

        (await UpdateAsync(type.Id, blank))!.Notes.Should().BeNull();
        (await StoredAsync(type.Id)).Should().BeNull();
    }

    [Fact]
    public async Task LoggingAMaintenance_LeavesTheMemoUntouched()
    {
        var type = await CreateAsync("Penser au ramonage");

        await CreateService().CreateInterventionAsync(type.Id,
            new CreateInterventionRequestDto(date: DateOnly.FromDateTime(DateTime.UtcNow), cost: null, provider: null, notes: "Fait"), _ownerId);

        (await StoredAsync(type.Id)).Should().Be("Penser au ramonage");
    }

    [Fact]
    public async Task List_CarriesTheMemoInTheStatusDto()
    {
        var type = await CreateAsync("Mémo listé");

        var listed = (await ListMaintenancesAsync()).Single(t => t.Id == type.Id);

        listed.Notes.Should().Be("Mémo listé");
    }

    [Fact]
    public void CalculatorStatusDto_CarriesTheSnapshotMemo()
    {
        var snapshot = new MaintenanceSnapshot(Guid.NewGuid(), "Filtre", 12, ScheduleMode.AfterLastTime,
            null, null, null, Guid.NewGuid(), DateTime.UtcNow, null, Notes: "Acheter un filtre");

        new MaintenanceCalculatorService(new FixedBusinessDate(DateOnly.FromDateTime(DateTime.UtcNow))).CalculateMaintenanceWithStatus(snapshot).Notes.Should().Be("Acheter un filtre");
    }

    [Fact]
    public void MemoLimit_Is2000Characters_OnCreateAndUpdateRequests()
    {
        foreach (var dto in new[] { typeof(CreateMaintenanceRequestDto), typeof(UpdateMaintenanceRequestDto) })
        {
            // Positional records: the attribute sits on the constructor parameter.
            var attribute = dto.GetConstructors().Single().GetParameters().Single(p => p.Name == "Notes")
                .GetCustomAttributes(inherit: true).OfType<System.ComponentModel.DataAnnotations.StringLengthAttribute>().Single();

            attribute.IsValid(new string('a', 2000)).Should().BeTrue(dto.Name);
            attribute.IsValid(new string('a', 2001)).Should().BeFalse(dto.Name);
        }
    }
}
