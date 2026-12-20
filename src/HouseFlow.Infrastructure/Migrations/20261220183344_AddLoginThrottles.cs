using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HouseFlow.Infrastructure.Migrations;

/// <inheritdoc />
public partial class AddLoginThrottles : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "LoginThrottles",
            columns: table => new
            {
                KeyHash = table.Column<byte[]>(type: "bytea", maxLength: 32, nullable: false),
                FailureCount = table.Column<int>(type: "integer", nullable: false),
                LastFailureAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                LockedUntil = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_LoginThrottles", x => x.KeyHash);
            });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "LoginThrottles");
    }
}
