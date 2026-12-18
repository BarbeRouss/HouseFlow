using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HouseFlow.Infrastructure.Migrations;

/// <summary>
/// Ubiquitous language (#465): <c>MaintenanceTypes</c> becomes <c>Maintenances</c>, <c>MaintenanceInstances</c> becomes
/// <c>Interventions</c>, <c>MaintenanceTypeId</c> becomes <c>MaintenanceId</c> and <c>CanLogMaintenance</c> becomes
/// <c>CanLogInterventions</c>.
/// Hand-written: the EF scaffolding of an entity rename is a drop + create, which would lose every row. Only
/// renames here (PostgreSQL metadata operations: no data is copied, the ids are unchanged), constraints and indexes
/// included so that the names match what a fresh database gets from the model.
/// </summary>
public partial class RenameMaintenanceVocabulary : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.RenameTable(name: "MaintenanceTypes", newName: "Maintenances");
        migrationBuilder.RenameTable(name: "MaintenanceInstances", newName: "Interventions");

        migrationBuilder.RenameColumn(name: "MaintenanceTypeId", table: "Interventions", newName: "MaintenanceId");
        migrationBuilder.RenameColumn(name: "CanLogMaintenance", table: "HouseMembers", newName: "CanLogInterventions");

        // Renaming a PRIMARY KEY constraint renames its index as well.
        migrationBuilder.Sql("""ALTER TABLE "Maintenances" RENAME CONSTRAINT "PK_MaintenanceTypes" TO "PK_Maintenances";""");
        migrationBuilder.Sql("""ALTER TABLE "Maintenances" RENAME CONSTRAINT "FK_MaintenanceTypes_Devices_DeviceId" TO "FK_Maintenances_Devices_DeviceId";""");
        migrationBuilder.Sql("""ALTER TABLE "Interventions" RENAME CONSTRAINT "PK_MaintenanceInstances" TO "PK_Interventions";""");
        migrationBuilder.Sql("""ALTER TABLE "Interventions" RENAME CONSTRAINT "FK_MaintenanceInstances_MaintenanceTypes_MaintenanceTypeId" TO "FK_Interventions_Maintenances_MaintenanceId";""");

        migrationBuilder.RenameIndex(name: "IX_MaintenanceTypes_DeviceId", table: "Maintenances", newName: "IX_Maintenances_DeviceId");
        migrationBuilder.RenameIndex(name: "IX_MaintenanceInstances_Date", table: "Interventions", newName: "IX_Interventions_Date");
        migrationBuilder.RenameIndex(name: "IX_MaintenanceInstances_MaintenanceTypeId", table: "Interventions", newName: "IX_Interventions_MaintenanceId");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.RenameIndex(name: "IX_Interventions_MaintenanceId", table: "Interventions", newName: "IX_MaintenanceInstances_MaintenanceTypeId");
        migrationBuilder.RenameIndex(name: "IX_Interventions_Date", table: "Interventions", newName: "IX_MaintenanceInstances_Date");
        migrationBuilder.RenameIndex(name: "IX_Maintenances_DeviceId", table: "Maintenances", newName: "IX_MaintenanceTypes_DeviceId");

        migrationBuilder.Sql("""ALTER TABLE "Interventions" RENAME CONSTRAINT "FK_Interventions_Maintenances_MaintenanceId" TO "FK_MaintenanceInstances_MaintenanceTypes_MaintenanceTypeId";""");
        migrationBuilder.Sql("""ALTER TABLE "Interventions" RENAME CONSTRAINT "PK_Interventions" TO "PK_MaintenanceInstances";""");
        migrationBuilder.Sql("""ALTER TABLE "Maintenances" RENAME CONSTRAINT "FK_Maintenances_Devices_DeviceId" TO "FK_MaintenanceTypes_Devices_DeviceId";""");
        migrationBuilder.Sql("""ALTER TABLE "Maintenances" RENAME CONSTRAINT "PK_Maintenances" TO "PK_MaintenanceTypes";""");

        migrationBuilder.RenameColumn(name: "CanLogInterventions", table: "HouseMembers", newName: "CanLogMaintenance");
        migrationBuilder.RenameColumn(name: "MaintenanceId", table: "Interventions", newName: "MaintenanceTypeId");

        migrationBuilder.RenameTable(name: "Interventions", newName: "MaintenanceInstances");
        migrationBuilder.RenameTable(name: "Maintenances", newName: "MaintenanceTypes");
    }
}
