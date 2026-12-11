using HouseFlow.Application.Common;
using HouseFlow.Application.Interfaces;
using HouseFlow.Core;
using HouseFlow.Core.Entities;
using HouseFlow.Core.Enums;
using HouseFlow.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using BCryptNet = BCrypt.Net.BCrypt;

namespace HouseFlow.Infrastructure.Seeding;

/// <summary>
/// #435 — static, deterministic dataset of the demo account (<see cref="AdminBootstrap.DemoEmail"/>) shown on
/// previews, staging and preprod (<c>DEMO_MODE=true</c>, never in production).
/// <list type="bullet">
///   <item><b>Relative dates</b>: everything is expressed from the single seed day <c>D</c> (Europe/Paris, from the
///   injected <see cref="TimeProvider"/>), so another seed day gives other dates but the same statuses and gaps.
///   Record dates are derived from the <i>targeted due date</i> (<c>(D + gap) − period</c>), not the other way
///   round. Calendar months are not reversible at month ends: a gap may then vary by one day, a status never.</item>
///   <item><b>No randomness</b>: every id is a constant; the only non-deterministic value is the BCrypt salt of the
///   password hash.</item>
///   <item><b>Computed statuses</b>: nothing status-related is stored; the application computes it on read. Only the
///   R2 baseline of the type created with « Je ne sais pas » is stored, as the creation flow does.</item>
///   <item><b>Idempotent</b>: nothing is created or modified when the demo account already exists.</item>
/// </list>
/// </summary>
public class DemoDataSeeder
{
    private const string DemoPassword = "Demo@2026!";

    // Fixed identifiers (hand-picked constants — no Guid.NewGuid()).
    private static readonly Guid UserId = new("d3a0c000-0000-4000-8000-000000000001");
    private static readonly Guid NamurHouseId = new("d3a0c000-0000-4000-8000-000000000101");
    private static readonly Guid SpaHouseId = new("d3a0c000-0000-4000-8000-000000000102");
    private static readonly Guid NamurMemberId = new("d3a0c000-0000-4000-8000-000000000201");
    private static readonly Guid SpaMemberId = new("d3a0c000-0000-4000-8000-000000000202");

    private readonly HouseFlowDbContext _context;
    private readonly IConfiguration _configuration;
    private readonly TimeProvider _timeProvider;
    private readonly IMaintenanceCalculatorService _calculator;
    private readonly ILogger<DemoDataSeeder> _logger;

    public DemoDataSeeder(
        HouseFlowDbContext context,
        IConfiguration configuration,
        TimeProvider timeProvider,
        IMaintenanceCalculatorService calculator,
        ILogger<DemoDataSeeder> logger)
    {
        _context = context;
        _configuration = configuration;
        _timeProvider = timeProvider;
        _calculator = calculator;
        _logger = logger;
    }

    /// <summary>Seeds the demo account and its dataset. Returns false when nothing was done (not in DEMO_MODE, or already seeded).</summary>
    public async Task<bool> SeedAsync(CancellationToken cancellationToken = default)
    {
        if (!AdminBootstrap.IsDemoMode(_configuration)) return false;
        if (await _context.Users.AnyAsync(u => u.Email == AdminBootstrap.DemoEmail, cancellationToken)) return false;

        var now = _timeProvider.GetUtcNow().UtcDateTime;
        var today = ParisClock.Today(_timeProvider); // D, read once

        _context.Users.Add(new User
        {
            Id = UserId,
            Email = AdminBootstrap.DemoEmail,
            PasswordHash = BCryptNet.HashPassword(DemoPassword),
            FirstName = "Demo",
            LastName = "User",
            IsAdmin = true,
            CreatedAt = now
        });

        AddHouse(NamurHouseId, NamurMemberId, "Maison de Namur", HouseColors.Indigo, now);
        AddHouse(SpaHouseId, SpaMemberId, "Chalet de Spa", HouseColors.Orange, now);

        // Due in D + gap: last record = (D + gap) − period.
        DateTime LastFor(int gapDays, int periodMonths) => today.AddDays(gapDays).AddMonths(-periodMonths);

        // ── Maison de Namur ──────────────────────────────────────────────────────────────────────
        var boilerLast = LastFor(12, 12); // due D + 12 → À faire
        AddDevice(1, NamurHouseId, "Chaudière", "Chaudière Gaz", "Viessmann", "Vitodens 100", now,
            AddType(1, "Entretien annuel", Periodicity.Annual, now, notes: null,
                new Record(boilerLast, 135m, "Chauffage Delvaux", "Remplacement du joint de brûleur"),
                new Record(boilerLast.AddYears(-1), 125m, "Chauffage Delvaux", null),
                new Record(boilerLast.AddYears(-2), null, null, null)));

        AddDevice(2, NamurHouseId, "Détecteur de fumée", "Détecteur de Fumée", null, null, now,
            AddType(2, "Test", Periodicity.Annual, now, notes: null,
                new Record(LastFor(26, 12), null, null, "Pile changée"))); // due D + 26 → À faire

        var ventLast = today.AddMonths(-2); // due D + 4 months → À jour
        AddDevice(3, NamurHouseId, "VMC", "VMC", "Aldes", "InspirAIR", now,
            AddType(3, "Nettoyage des bouches", Periodicity.Semestrial, now, notes: null,
                new Record(ventLast, 45m, "Aéro Services", null),
                new Record(ventLast.AddMonths(-6), null, null, null)));

        // « À date fixe », tous les 2 ans à partir du jour de la dernière visite: the record covers its own occurrence.
        var circuitLast = today.AddMonths(-5);
        var circuit = AddType(4, "Contrôle du circuit", Periodicity.Biennial, now, notes: null,
            new Record(circuitLast, 210m, "Froid & Confort", "Pression et fluide vérifiés")); // due D + 19 months → À jour
        circuit.ScheduleMode = ScheduleMode.FixedDate;
        circuit.AnchorDay = circuitLast.Day;
        circuit.AnchorMonth = circuitLast.Month;
        circuit.AnchorYear = circuitLast.Year;
        AddDevice(4, NamurHouseId, "Pompe à chaleur", "Pompe à Chaleur", "Daikin", "Altherma", now, circuit);

        // ── Chalet de Spa ────────────────────────────────────────────────────────────────────────
        var stoveLast = LastFor(-8, 12); // due D − 8 → En retard (8 jours)
        AddDevice(5, SpaHouseId, "Poêle à bois", "Poêle à Bois", "Invicta", "Ardenne", now,
            AddType(5, "Ramonage", Periodicity.Annual, now, "Prévoir le ramoneur avant la saison de chauffe",
                new Record(stoveLast, 80m, "Ramonage Ardennais", null),
                new Record(stoveLast.AddYears(-1), null, null, null)));

        AddDevice(6, SpaHouseId, "Chauffe-eau", "Chauffe-eau", "Atlantic", "Zénéo", now,
            AddType(6, "Groupe de sécurité", Periodicity.Biennial, now, notes: null,
                new Record(LastFor(-60, 24), null, null, null))); // due D − 60 → En retard (60 jours)

        // « Je ne sais pas »: no record, R2 baseline = creation + 30 days (D + 30 → À faire).
        AddDevice(7, SpaHouseId, "Climatisation", "Climatisation", null, null, now,
            AddType(7, "Nettoyage des filtres", Periodicity.Annual, now, notes: null,
                baseline: _calculator.NoHistoryBaseline(now, olderThanKnown: false)));

        AddDevice(8, SpaHouseId, "Pompe hydrophore", "Pompe hydrophore", "Grundfos", "JP", now,
            AddType(8, "Contrôle de pression", Periodicity.Semestrial, now, notes: null,
                new Record(today.AddMonths(-1), null, null, "Pressostat réglé à 2,5 bar"))); // due D + 5 months → À jour

        AddDevice(9, SpaHouseId, "Alarme", "Alarme", null, null, now,
            AddType(9, "Remplacement de la batterie", Periodicity.None, now, notes: null,
                new Record(today.AddMonths(-3), 30m, "Sécurité Ardenne", null))); // no period: no due date, no status

        await _context.SaveChangesAsync(cancellationToken); // one transaction
        _logger.LogInformation("Demo user and static demo dataset seeded (DEMO_MODE)");
        return true;
    }

    private sealed record Record(DateTime Date, decimal? Cost, string? Provider, string? Notes);

    private void AddHouse(Guid houseId, Guid memberId, string name, string colorKey, DateTime now)
    {
        _context.Houses.Add(new House { Id = houseId, Name = name, ColorKey = colorKey, UserId = UserId, CreatedAt = now });
        _context.HouseMembers.Add(new HouseMember
        {
            Id = memberId,
            UserId = UserId,
            HouseId = houseId,
            Role = HouseRole.Owner,
            CanLogMaintenance = true,
            CanViewCosts = true,
            CreatedAt = now
        });
    }

    private void AddDevice(int n, Guid houseId, string name, string type, string? brand, string? model, DateTime now, MaintenanceType maintenanceType)
    {
        var device = new Device
        {
            Id = Fixed(0x300, n),
            Name = name,
            Type = type,
            Brand = brand,
            Model = model,
            HouseId = houseId,
            CreatedAt = now
        };
        maintenanceType.DeviceId = device.Id;
        _context.Devices.Add(device);
        _context.MaintenanceTypes.Add(maintenanceType);
    }

    private MaintenanceType AddType(
        int n, string name, Periodicity periodicity, DateTime now, string? notes, params Record[] records) =>
        AddType(n, name, periodicity, now, notes, baseline: null, records);

    private MaintenanceType AddType(
        int n, string name, Periodicity periodicity, DateTime now, string? notes, DateTime? baseline, params Record[] records)
    {
        var type = new MaintenanceType
        {
            Id = Fixed(0x400, n),
            Name = name,
            Periodicity = periodicity,
            Notes = notes,
            BaselineDueDate = baseline,
            CreatedAt = now
        };
        for (var i = 0; i < records.Length; i++)
        {
            var record = records[i];
            _context.MaintenanceInstances.Add(new MaintenanceInstance
            {
                Id = Fixed(0x500 + n, i + 1),
                MaintenanceTypeId = type.Id,
                Date = ParisClock.AsDate(record.Date),
                Cost = record.Cost,
                Provider = record.Provider,
                Notes = record.Notes,
                CreatedAt = ParisClock.AsDate(record.Date)
            });
        }
        return type;
    }

    /// <summary>
    /// Fixed id of the nth device (<c>0x3NN</c>), type (<c>0x4NN</c>) or record (<c>0x5{type}-{index}</c>): the layout is
    /// part of the dataset, never derived from a clock or a random source.
    /// </summary>
    private static Guid Fixed(int kind, int n) =>
        new($"d3a0c000-0000-4000-8000-{kind:x4}{n:x8}");
}
