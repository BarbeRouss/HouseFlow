using FluentAssertions;
using HouseFlow.Application.Common;
using HouseFlow.Application.Services;
using HouseFlow.Core.Entities;
using HouseFlow.Core.Enums;
using HouseFlow.Infrastructure.Data;
using HouseFlow.Infrastructure.Seeding;
using HouseFlow.UnitTests.Validation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using BCryptNet = BCrypt.Net.BCrypt;

namespace HouseFlow.UnitTests.Seeding;

/// <summary>#435 — static, deterministic demo dataset of the demo account (DEMO_MODE only).</summary>
public class DemoDataSeederTests
{
    // 12:00 in Paris (CEST); the seed days avoid 29 February so every month shift is reversible.
    private static readonly DateTimeOffset SeedA = new(2026, 6, 15, 10, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset SeedB = new(2026, 9, 10, 10, 0, 0, TimeSpan.Zero);

    private static HouseFlowDbContext NewContext() =>
        new(new DbContextOptionsBuilder<HouseFlowDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options);

    private static IConfiguration Config(string? demoMode) =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(demoMode is null ? [] : new Dictionary<string, string?> { ["DEMO_MODE"] = demoMode })
            .Build();

    private static DemoDataSeeder NewSeeder(HouseFlowDbContext context, DateTimeOffset now, string? demoMode = "true")
    {
        var clock = new FixedTimeProvider(now);
        return new DemoDataSeeder(context, Config(demoMode), clock, new MaintenanceCalculatorService(clock), NullLogger<DemoDataSeeder>.Instance);
    }

    private static async Task<HouseFlowDbContext> SeededAsync(DateTimeOffset now)
    {
        var context = NewContext();
        (await NewSeeder(context, now).SeedAsync()).Should().BeTrue();
        return context;
    }

    private static async Task<List<MaintenanceTypeSnapshot>> SnapshotsAsync(HouseFlowDbContext context, Guid? houseId = null)
    {
        var types = await context.MaintenanceTypes
            .Include(t => t.MaintenanceInstances)
            .Include(t => t.Device)
            .Where(t => houseId == null || t.Device!.HouseId == houseId)
            .ToListAsync();
        return types.Select(MaintenanceTypeSnapshot.From).ToList();
    }

    [Fact]
    public async Task Seed_CreatesTheExpectedContent()
    {
        await using var context = await SeededAsync(SeedA);

        var user = await context.Users.SingleAsync();
        user.Email.Should().Be(AdminBootstrap.DemoEmail);
        user.IsAdmin.Should().BeTrue();
        user.FirstName.Should().Be("Demo");
        user.LastName.Should().Be("User");
        BCryptNet.Verify("Demo@2026!", user.PasswordHash).Should().BeTrue();

        (await context.Houses.Select(h => h.Name).ToListAsync()).Should().BeEquivalentTo("Maison de Namur", "Chalet de Spa");
        (await context.Houses.AnyAsync(h => h.Name == "Ma maison")).Should().BeFalse();
        var members = await context.HouseMembers.ToListAsync();
        members.Should().HaveCount(2).And.OnlyContain(m => m.UserId == user.Id && m.Role == HouseRole.Owner && m.CanLogMaintenance);

        (await context.Devices.CountAsync()).Should().Be(9);
        (await context.MaintenanceTypes.CountAsync()).Should().Be(9);
        (await context.MaintenanceInstances.CountAsync()).Should().Be(12);
        (await context.Devices.Where(d => d.House!.Name == "Maison de Namur").CountAsync()).Should().Be(4);
        (await context.Devices.Where(d => d.House!.Name == "Chalet de Spa").CountAsync()).Should().Be(5);

        var devices = await context.Devices.ToListAsync();
        devices.Select(d => d.Type).Should().BeEquivalentTo(
            "Chaudière Gaz", "Détecteur de Fumée", "VMC", "Pompe à Chaleur",
            "Poêle à Bois", "Chauffe-eau", "Climatisation", "Pompe hydrophore", "Alarme");
        devices.Single(d => d.Name == "Chaudière").Should().Match<Device>(d => d.Brand == "Viessmann" && d.Model == "Vitodens 100");
        devices.Single(d => d.Name == "Détecteur de fumée").Brand.Should().BeNull();

        // Periodicities, memo.
        var types = await context.MaintenanceTypes.ToListAsync();
        types.Single(t => t.Name == "Entretien annuel").Periodicity.Should().Be(Periodicity.Annual);
        types.Single(t => t.Name == "Nettoyage des bouches").Periodicity.Should().Be(Periodicity.Semestrial);
        types.Single(t => t.Name == "Contrôle du circuit").Periodicity.Should().Be(Periodicity.Biennial);
        types.Single(t => t.Name == "Groupe de sécurité").Periodicity.Should().Be(Periodicity.Biennial);
        // « À date fixe » every 2 years: the grid starts on the day of the last visit (5 months ago).
        types.Single(t => t.Name == "Contrôle du circuit").Should().Match<MaintenanceType>(t =>
            t.ScheduleMode == ScheduleMode.FixedDate && t.AnchorYear != null && t.AnchorMonth != null && t.AnchorDay != null);
        types.Single(t => t.Name == "Groupe de sécurité").ScheduleMode.Should().Be(ScheduleMode.AfterLastTime);
        types.Single(t => t.Name == "Remplacement de la batterie").Periodicity.Should().Be(Periodicity.None);
        types.Single(t => t.Name == "Ramonage").Notes.Should().Be("Prévoir le ramoneur avant la saison de chauffe");
        types.Where(t => t.Name != "Ramonage").Should().OnlyContain(t => t.Notes == null);
    }

    [Fact]
    public async Task Seed_BoilerHistory_HasThreeRecordsWithAndWithoutCostProviderNotes()
    {
        await using var context = await SeededAsync(SeedA);

        var records = await context.MaintenanceInstances
            .Where(i => i.MaintenanceType!.Name == "Entretien annuel")
            .OrderByDescending(i => i.Date)
            .ToListAsync();

        records.Should().HaveCount(3);
        records[0].Should().Match<MaintenanceInstance>(r => r.Cost == 135m && r.Provider == "Chauffage Delvaux" && r.Notes == "Remplacement du joint de brûleur");
        records[1].Should().Match<MaintenanceInstance>(r => r.Cost == 125m && r.Provider == "Chauffage Delvaux" && r.Notes == null);
        records[2].Should().Match<MaintenanceInstance>(r => r.Cost == null && r.Provider == null && r.Notes == null);
        records[0].Date.Should().Be(new DateTime(2025, 6, 27, 0, 0, 0, DateTimeKind.Utc)); // D − 12 months + 12 days
        records[1].Date.Should().Be(records[0].Date.AddYears(-1));
        records[2].Date.Should().Be(records[0].Date.AddYears(-2));

        // Only the filter-cleaning type has no record at all.
        var withoutRecord = await context.MaintenanceTypes.Where(t => !t.MaintenanceInstances.Any()).Select(t => t.Name).ToListAsync();
        withoutRecord.Should().Equal("Nettoyage des filtres");
    }

    [Fact]
    public async Task Seed_StatusesAreComputedByTheApplication_2Overdue_3Pending_3UpToDate()
    {
        await using var context = await SeededAsync(SeedA);
        var calculator = new MaintenanceCalculatorService(new FixedTimeProvider(SeedA));

        var all = await SnapshotsAsync(context);
        var summary = calculator.Summarize(all);
        summary.Should().Be(new MaintenanceStatusSummary(8, 3, 3, 2, MaintenanceStatuses.Overdue, 38));

        var namur = await context.Houses.SingleAsync(h => h.Name == "Maison de Namur");
        var spa = await context.Houses.SingleAsync(h => h.Name == "Chalet de Spa");
        calculator.Summarize(await SnapshotsAsync(context, namur.Id)).Should().Match<MaintenanceStatusSummary>(
            s => s.Status == MaintenanceStatuses.Pending && s.Pending == 2 && s.UpToDate == 2 && s.Overdue == 0);
        calculator.Summarize(await SnapshotsAsync(context, spa.Id)).Should().Match<MaintenanceStatusSummary>(
            s => s.Status == MaintenanceStatuses.Overdue && s.Overdue == 2 && s.Pending == 1 && s.UpToDate == 1);

        var statuses = all.Where(t => t.HasPeriod).ToDictionary(
            t => t.Name,
            t => calculator.CalculateMaintenanceTypeWithStatus(t).Status);
        statuses.Should().Equal(new Dictionary<string, string>
        {
            ["Entretien annuel"] = MaintenanceStatuses.Pending,
            ["Test"] = MaintenanceStatuses.Pending,
            ["Nettoyage des bouches"] = MaintenanceStatuses.UpToDate,
            ["Contrôle du circuit"] = MaintenanceStatuses.UpToDate,
            ["Ramonage"] = MaintenanceStatuses.Overdue,
            ["Groupe de sécurité"] = MaintenanceStatuses.Overdue,
            ["Nettoyage des filtres"] = MaintenanceStatuses.Pending,
            ["Contrôle de pression"] = MaintenanceStatuses.UpToDate,
        });

        // « Sans période »: no status, counted nowhere, but its record exists.
        var noPeriod = all.Single(t => !t.HasPeriod);
        noPeriod.Name.Should().Be("Remplacement de la batterie");
        calculator.Summarize([noPeriod]).Status.Should().Be(MaintenanceStatuses.None);
        noPeriod.LastMaintenanceDate.Should().NotBeNull();
    }

    [Theory]
    [MemberData(nameof(SeedDays))]
    public async Task Seed_OnAnyDay_GivesTheSameGapsAndStatuses(DateTimeOffset seedDay)
    {
        await using var context = await SeededAsync(seedDay);
        var calculator = new MaintenanceCalculatorService(new FixedTimeProvider(seedDay));
        var today = ParisClock.Today(new FixedTimeProvider(seedDay));
        var all = await SnapshotsAsync(context);

        DateTime Due(string name) => calculator.CalculateNextDueDate(all.Single(t => t.Name == name));

        Due("Entretien annuel").Should().Be(today.AddDays(12));
        Due("Test").Should().Be(today.AddDays(26));
        Due("Nettoyage des filtres").Should().Be(today.AddDays(30));
        Due("Ramonage").Should().Be(today.AddDays(-8));
        Due("Groupe de sécurité").Should().Be(today.AddDays(-60));
        Due("Nettoyage des bouches").Should().Be(today.AddMonths(4));
        Due("Contrôle du circuit").Should().Be(today.AddMonths(19));
        Due("Contrôle de pression").Should().Be(today.AddMonths(5));

        calculator.Summarize(all).Should().Be(new MaintenanceStatusSummary(8, 3, 3, 2, MaintenanceStatuses.Overdue, 38));

        // The no-history baseline is D + 30 whatever the seed day.
        (await context.MaintenanceTypes.SingleAsync(t => t.Name == "Nettoyage des filtres")).BaselineDueDate
            .Should().Be(today.AddDays(30));
    }

    public static TheoryData<DateTimeOffset> SeedDays => new()
    {
        SeedA,
        SeedB,
        new DateTimeOffset(2027, 1, 20, 8, 30, 0, TimeSpan.Zero),
        new DateTimeOffset(2026, 3, 27, 23, 30, 0, TimeSpan.Zero), // 00:30 on 28 March in Paris: the Paris day is the seed day
    };

    [Fact]
    public async Task Seed_IsIdempotent_TwoRunsGiveOneDataset()
    {
        await using var context = NewContext();

        (await NewSeeder(context, SeedA).SeedAsync()).Should().BeTrue();
        (await NewSeeder(context, SeedB).SeedAsync()).Should().BeFalse();

        (await context.Users.CountAsync()).Should().Be(1);
        (await context.Houses.CountAsync()).Should().Be(2);
        (await context.Devices.CountAsync()).Should().Be(9);
        (await context.MaintenanceTypes.CountAsync()).Should().Be(9);
        (await context.MaintenanceInstances.CountAsync()).Should().Be(12);
    }

    [Fact]
    public async Task Seed_WhenDemoAccountExists_CreatesAndModifiesNothing()
    {
        await using var context = NewContext();
        var existing = new User
        {
            Id = Guid.NewGuid(),
            Email = AdminBootstrap.DemoEmail,
            PasswordHash = "existing-hash",
            FirstName = "Edited",
            LastName = "ByTester",
            CreatedAt = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc)
        };
        context.Users.Add(existing);
        await context.SaveChangesAsync();

        (await NewSeeder(context, SeedA).SeedAsync()).Should().BeFalse();

        (await context.Houses.CountAsync()).Should().Be(0);
        (await context.Devices.CountAsync()).Should().Be(0);
        var user = await context.Users.SingleAsync();
        user.Id.Should().Be(existing.Id);
        user.FirstName.Should().Be("Edited");
        user.PasswordHash.Should().Be("existing-hash");
    }

    [Fact]
    public async Task Seed_IsDeterministic_TwoEmptyDatabasesGiveTheSameRows_IdsIncluded()
    {
        await using var first = await SeededAsync(SeedA);
        await using var second = await SeededAsync(SeedA);

        (await Dump(first)).Should().Equal(await Dump(second));

        // The BCrypt salt is the one assumed exception: the hash differs, the password verifies on both.
        var hashA = (await first.Users.SingleAsync()).PasswordHash;
        var hashB = (await second.Users.SingleAsync()).PasswordHash;
        hashA.Should().NotBe(hashB);
        BCryptNet.Verify("Demo@2026!", hashA).Should().BeTrue();
        BCryptNet.Verify("Demo@2026!", hashB).Should().BeTrue();
    }

    private static async Task<List<string>> Dump(HouseFlowDbContext c)
    {
        var rows = new List<string>();
        rows.AddRange((await c.Users.ToListAsync()).Select(u =>
            $"user|{u.Id}|{u.Email}|{u.FirstName}|{u.LastName}|{u.IsAdmin}|{u.CreatedAt:O}"));
        rows.AddRange((await c.Houses.ToListAsync()).Select(h =>
            $"house|{h.Id}|{h.Name}|{h.ColorKey}|{h.UserId}|{h.CreatedAt:O}"));
        rows.AddRange((await c.HouseMembers.ToListAsync()).Select(m =>
            $"member|{m.Id}|{m.UserId}|{m.HouseId}|{m.Role}|{m.CanLogMaintenance}|{m.CanViewCosts}"));
        rows.AddRange((await c.Devices.ToListAsync()).Select(d =>
            $"device|{d.Id}|{d.HouseId}|{d.Name}|{d.Type}|{d.Brand}|{d.Model}|{d.CreatedAt:O}"));
        rows.AddRange((await c.MaintenanceTypes.ToListAsync()).Select(t =>
            $"type|{t.Id}|{t.DeviceId}|{t.Name}|{t.Periodicity}|{t.Notes}|{t.BaselineDueDate:O}|{t.CreatedAt:O}"));
        rows.AddRange((await c.MaintenanceInstances.ToListAsync()).Select(i =>
            $"record|{i.Id}|{i.MaintenanceTypeId}|{i.Date:O}|{i.Cost}|{i.Provider}|{i.Notes}|{i.CreatedAt:O}"));
        rows.Sort(StringComparer.Ordinal);
        return rows;
    }

    [Theory]
    [InlineData(null)]
    [InlineData("false")]
    [InlineData("")]
    public async Task Seed_WithoutDemoMode_DoesNothing(string? demoMode)
    {
        await using var context = NewContext();

        (await NewSeeder(context, SeedA, demoMode).SeedAsync()).Should().BeFalse();

        (await context.Users.CountAsync()).Should().Be(0);
        (await context.Houses.CountAsync()).Should().Be(0);
        (await context.Devices.CountAsync()).Should().Be(0);
    }
}
