using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HouseFlow.Infrastructure.Migrations;

/// <summary>
/// #478 — the application no longer guesses a due date: the stored baseline (« Je ne sais pas » = creation + 30 days,
/// « Plus ancien » = creation day) is dropped, without data transformation. A « Après la dernière fois » type with no
/// record becomes « À renseigner » (no due date); a « À date fixe » one follows its grid from today. Existing
/// interventions, « Date approximative (mois) » ones included, are untouched.
/// </summary>
public partial class DropBaselineDueDate : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "BaselineDueDate",
            table: "Maintenances");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<DateOnly>(
            name: "BaselineDueDate",
            table: "Maintenances",
            type: "date",
            nullable: true);
    }
}
