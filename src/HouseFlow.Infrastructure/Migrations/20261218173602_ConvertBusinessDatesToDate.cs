using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HouseFlow.Infrastructure.Migrations;

/// <summary>
/// #480: a due date, an intervention date and an install date are calendar days without time or time zone. The three
/// <c>timestamp with time zone</c> columns (<c>Interventions.Date</c>, <c>Maintenances.BaselineDueDate</c>,
/// <c>Devices.InstallDate</c>) become <c>date</c>.
/// Hand-written: the EF scaffolding emits a plain <c>ALTER COLUMN … TYPE</c>, which PostgreSQL converts with the session
/// time zone, so the day could move. The conversion is explicit: the UTC day of the stored instant. The stored values are
/// UTC midnights (the convention of the former Europe/Paris rule), whose UTC day is the day displayed so far: no date
/// changes day. A value that is not at midnight (legacy rows) keeps the day it was displayed on, which was its UTC date.
/// <para>
/// <see cref="Down"/> gives back the UTC midnight of each day.
/// </para>
/// </summary>
public partial class ConvertBusinessDatesToDate : Migration
{
    /// <summary>The columns converted, as (table, column).</summary>
    public static readonly (string Table, string Column)[] Columns =
    [
        ("Interventions", "Date"),
        ("Maintenances", "BaselineDueDate"),
        ("Devices", "InstallDate"),
    ];

    /// <summary>SQL of <see cref="Up"/> (one statement per column), run as is by the migration test.</summary>
    public static string UpSql(string table, string column) => $"""
        ALTER TABLE "{table}" ALTER COLUMN "{column}" TYPE date USING ("{column}" AT TIME ZONE 'UTC')::date;
        """;

    /// <summary>SQL of <see cref="Down"/>.</summary>
    public static string DownSql(string table, string column) => $"""
        ALTER TABLE "{table}" ALTER COLUMN "{column}" TYPE timestamp with time zone USING ("{column}"::timestamp AT TIME ZONE 'UTC');
        """;

    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        foreach (var (table, column) in Columns)
            migrationBuilder.Sql(UpSql(table, column));
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        foreach (var (table, column) in Columns)
            migrationBuilder.Sql(DownSql(table, column));
    }
}
