using FluentAssertions;
using HouseFlow.Application.Common;
using HouseFlow.Application.DTOs;
using HouseFlow.Application.Services;
using HouseFlow.Core.Entities;
using HouseFlow.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace HouseFlow.UnitTests.Services;

/// <summary>
/// #416 — memo of a maintenance type: storage rules (trim, blank = none), partial update semantics
/// (null = unchanged, blank = cleared) and propagation to the status DTO. HTTP-level rules (400 at 2001
/// characters, 403 for tenant / reader, every endpoint) are covered by the integration tests.
/// </summary>
public class MaintenanceTypeNotesTests
{
    private readonly HouseFlowDbContext _context = new(new DbContextOptionsBuilder<HouseFlowDbContext>()
        .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
        .Options);

    private readonly Guid _ownerId = Guid.NewGuid();
    private Guid _deviceId;

    private MaintenanceService CreateService() =>
        new(_context, new MaintenanceCalculatorService(), new HouseMemberService(_context));

    private async Task SeedDeviceAsync()
    {
        _context.Users.Add(new User { Id = _ownerId, Email = "owner@example.com", FirstName = "A", LastName = "B", PasswordHash = "x", CreatedAt = DateTime.UtcNow });
        var house = new House { Id = Guid.NewGuid(), Name = "Maison", UserId = _ownerId, CreatedAt = DateTime.UtcNow };
        _context.Houses.Add(house);
        _deviceId = Guid.NewGuid();
        _context.Devices.Add(new Device { Id = _deviceId, Name = "Poêle", Type = "Poêle à Bois", HouseId = house.Id, CreatedAt = DateTime.UtcNow });
        await _context.SaveChangesAsync();
    }

    private async Task<MaintenanceTypeDto> CreateAsync(string? notes)
    {
        await SeedDeviceAsync();
        return await CreateService().CreateMaintenanceTypeAsync(_deviceId,
            new CreateMaintenanceTypeRequestDto("Ramonage", Periodicity.Annual, null, Notes: notes), _ownerId);
    }

    private Task<MaintenanceTypeDto?> UpdateAsync(Guid typeId, string? notes) =>
        CreateService().UpdateMaintenanceTypeAsync(typeId,
            new UpdateMaintenanceTypeRequestDto(Name: null, Periodicity: null, CustomDays: null, Notes: notes), _ownerId);

    private Task<string?> StoredAsync(Guid typeId) =>
        _context.MaintenanceTypes.Where(t => t.Id == typeId).Select(t => t.Notes).SingleAsync();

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

        var updated = await CreateService().UpdateMaintenanceTypeAsync(type.Id,
            new UpdateMaintenanceTypeRequestDto(Name: "Ramonage annuel", Periodicity: null, CustomDays: null), _ownerId);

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

        await CreateService().LogMaintenanceAsync(type.Id,
            new LogMaintenanceRequestDto(date: DateTime.UtcNow.Date, cost: null, provider: null, notes: "Fait"), _ownerId);

        (await StoredAsync(type.Id)).Should().Be("Penser au ramonage");
    }

    [Fact]
    public async Task List_CarriesTheMemoInTheStatusDto()
    {
        var type = await CreateAsync("Mémo listé");

        var listed = (await CreateService().GetDeviceMaintenanceTypesAsync(_deviceId, _ownerId)).Single(t => t.Id == type.Id);

        listed.Notes.Should().Be("Mémo listé");
    }

    [Fact]
    public void CalculatorStatusDto_CarriesTheSnapshotMemo()
    {
        var snapshot = new MaintenanceTypeSnapshot(Guid.NewGuid(), "Filtre", Periodicity.Annual, null, null, ScheduleMode.AfterLastTime,
            null, null, null, Guid.NewGuid(), DateTime.UtcNow, null, null, Notes: "Acheter un filtre");

        new MaintenanceCalculatorService().CalculateMaintenanceTypeWithStatus(snapshot).Notes.Should().Be("Acheter un filtre");
    }

    [Fact]
    public void MemoLimit_Is2000Characters_OnCreateAndUpdateRequests()
    {
        foreach (var dto in new[] { typeof(CreateMaintenanceTypeRequestDto), typeof(UpdateMaintenanceTypeRequestDto) })
        {
            // Positional records: the attribute sits on the constructor parameter.
            var attribute = dto.GetConstructors().Single().GetParameters().Single(p => p.Name == "Notes")
                .GetCustomAttributes(inherit: true).OfType<System.ComponentModel.DataAnnotations.StringLengthAttribute>().Single();

            attribute.IsValid(new string('a', 2000)).Should().BeTrue(dto.Name);
            attribute.IsValid(new string('a', 2001)).Should().BeFalse(dto.Name);
        }
    }
}
