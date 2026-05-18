using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FleetManagement.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddFleetAlerts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "IdleSinceUtc",
                table: "Vehicles",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "InsideGeofenceId",
                table: "Vehicles",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "LastBatteryPercent",
                table: "Vehicles",
                type: "int",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "FleetAlertRules",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                    IsEnabled = table.Column<bool>(type: "bit", nullable: false),
                    RuleType = table.Column<int>(type: "int", nullable: false),
                    ParametersJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Channels = table.Column<int>(type: "int", nullable: false),
                    CooldownMinutes = table.Column<int>(type: "int", nullable: false),
                    RecipientEmails = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: true),
                    RecipientPhones = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    VehicleIdsJson = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FleetAlertRules", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "FleetAlertEvents",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RuleId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    VehicleId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RuleType = table.Column<int>(type: "int", nullable: false),
                    FiredAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Title = table.Column<string>(type: "nvarchar(512)", maxLength: 512, nullable: false),
                    Detail = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: true),
                    ChannelsDispatched = table.Column<int>(type: "int", nullable: false),
                    DispatchLog = table.Column<string>(type: "nvarchar(max)", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FleetAlertEvents", x => x.Id);
                    table.ForeignKey(
                        name: "FK_FleetAlertEvents_FleetAlertRules_RuleId",
                        column: x => x.RuleId,
                        principalTable: "FleetAlertRules",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_FleetAlertEvents_Vehicles_VehicleId",
                        column: x => x.VehicleId,
                        principalTable: "Vehicles",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateIndex(
                name: "IX_FleetAlertEvents_TenantId_FiredAtUtc",
                table: "FleetAlertEvents",
                columns: new[] { "TenantId", "FiredAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_FleetAlertEvents_TenantId_RuleId_FiredAtUtc",
                table: "FleetAlertEvents",
                columns: new[] { "TenantId", "RuleId", "FiredAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_FleetAlertEvents_TenantId_VehicleId_FiredAtUtc",
                table: "FleetAlertEvents",
                columns: new[] { "TenantId", "VehicleId", "FiredAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_FleetAlertEvents_RuleId",
                table: "FleetAlertEvents",
                column: "RuleId");

            migrationBuilder.CreateIndex(
                name: "IX_FleetAlertEvents_VehicleId",
                table: "FleetAlertEvents",
                column: "VehicleId");

            migrationBuilder.CreateIndex(
                name: "IX_FleetAlertRules_TenantId_IsEnabled",
                table: "FleetAlertRules",
                columns: new[] { "TenantId", "IsEnabled" });

            migrationBuilder.CreateIndex(
                name: "IX_FleetAlertRules_TenantId_RuleType",
                table: "FleetAlertRules",
                columns: new[] { "TenantId", "RuleType" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "FleetAlertEvents");
            migrationBuilder.DropTable(name: "FleetAlertRules");

            migrationBuilder.DropColumn(name: "IdleSinceUtc", table: "Vehicles");
            migrationBuilder.DropColumn(name: "InsideGeofenceId", table: "Vehicles");
            migrationBuilder.DropColumn(name: "LastBatteryPercent", table: "Vehicles");
        }
    }
}
