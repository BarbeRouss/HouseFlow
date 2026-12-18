using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HouseFlow.Infrastructure.Migrations;

/// <summary>
/// #477: one <c>IntervalMonths</c> column (calendar months between two due dates, null = « Sans période») replaces
/// <c>Periodicity</c> (enum stored as an integer), <c>CustomMonths</c> and <c>CustomDays</c>.
/// Hand-written: the EF scaffolding drops the columns without converting a single row.
/// <para>
/// Old <c>Periodicity</c> values, written as integers because the enum no longer exists: 0 Annual, 1 Semestrial,
/// 2 Quarterly, 3 Monthly, 4 Custom, 5 Biennial, 6 None.
/// Conversion: Monthly 1, Quarterly 3, Semestrial 6, Annual 12, Biennial 24, None null, Custom + CustomMonths n → n,
/// Custom + CustomDays d → max(1, round(d / 30.44)) (mean Gregorian month; capped at 120), a Custom with neither
/// (never produced by the API) and an unknown value 12, the former default of the due-date calculation.
/// </para>
/// <para>
/// The anchor stays as it is except two values that the model no longer carries: <c>AnchorYear</c> is set to null when
/// 12 is a multiple of the interval (the month alone places the grid, same due dates) and <c>AnchorMonth</c> when the
/// interval is one month (a monthly grid has no month, a former Custom 1 had one).
/// </para>
/// <para>
/// The number of rows converted from <c>CustomDays</c> (a count only, no data) is raised as a PostgreSQL WARNING
/// so that it appears in the log of the migration, to tell whether the case existed in production.
/// </para>
/// <para>
/// <see cref="Down"/> is best effort: 12 → Annual, 24 → Biennial… and any other interval → Custom + CustomMonths;
/// the days of a converted <c>CustomDays</c> are not restored.
/// </para>
/// </summary>
public partial class ReplacePeriodicityWithIntervalMonths : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>(
            name: "IntervalMonths",
            table: "Maintenances",
            type: "integer",
            nullable: true);

        migrationBuilder.Sql("""
            DO $$
            DECLARE converted integer;
            BEGIN
                SELECT count(*) INTO converted FROM "Maintenances"
                WHERE "Periodicity" = 4 AND "CustomMonths" IS NULL AND "CustomDays" IS NOT NULL;
                RAISE WARNING 'IntervalMonths migration: % CustomDays rows converted', converted;
            END
            $$;
            """);

        migrationBuilder.Sql("""
            UPDATE "Maintenances" SET "IntervalMonths" = CASE "Periodicity"
                WHEN 0 THEN 12
                WHEN 1 THEN 6
                WHEN 2 THEN 3
                WHEN 3 THEN 1
                WHEN 5 THEN 24
                WHEN 6 THEN NULL
                WHEN 4 THEN CASE
                    WHEN "CustomMonths" IS NOT NULL THEN LEAST(120, GREATEST(1, "CustomMonths"))
                    WHEN "CustomDays" IS NOT NULL THEN LEAST(120, GREATEST(1, ROUND("CustomDays" / 30.44)::integer))
                    ELSE 12
                END
                ELSE 12
            END;
            """);

        migrationBuilder.Sql("""
            UPDATE "Maintenances" SET "AnchorYear" = NULL
            WHERE "AnchorYear" IS NOT NULL AND "IntervalMonths" IS NOT NULL AND 12 % "IntervalMonths" = 0;
            """);
        migrationBuilder.Sql("""
            UPDATE "Maintenances" SET "AnchorMonth" = NULL
            WHERE "AnchorMonth" IS NOT NULL AND "IntervalMonths" = 1;
            """);

        migrationBuilder.DropColumn(name: "Periodicity", table: "Maintenances");
        migrationBuilder.DropColumn(name: "CustomMonths", table: "Maintenances");
        migrationBuilder.DropColumn(name: "CustomDays", table: "Maintenances");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>(
            name: "Periodicity",
            table: "Maintenances",
            type: "integer",
            nullable: false,
            defaultValue: 0);

        migrationBuilder.AddColumn<int>(
            name: "CustomMonths",
            table: "Maintenances",
            type: "integer",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "CustomDays",
            table: "Maintenances",
            type: "integer",
            nullable: true);

        migrationBuilder.Sql("""
            UPDATE "Maintenances" SET
                "Periodicity" = CASE
                    WHEN "IntervalMonths" IS NULL THEN 6
                    WHEN "IntervalMonths" = 1 THEN 3
                    WHEN "IntervalMonths" = 3 THEN 2
                    WHEN "IntervalMonths" = 6 THEN 1
                    WHEN "IntervalMonths" = 12 THEN 0
                    WHEN "IntervalMonths" = 24 THEN 5
                    ELSE 4
                END,
                "CustomMonths" = CASE WHEN "IntervalMonths" IN (1, 3, 6, 12, 24) THEN NULL ELSE "IntervalMonths" END;
            """);

        migrationBuilder.DropColumn(name: "IntervalMonths", table: "Maintenances");
    }
}
