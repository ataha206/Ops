using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FleetManagement.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddPersonGpsTracking : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "IdleSinceUtc",
                table: "Persons",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "InsideGeofenceId",
                table: "Persons",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "LastBatteryPercent",
                table: "Persons",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "LastGpsAtUtc",
                table: "Persons",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "LastHeadingDegrees",
                table: "Persons",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "LastLatitude",
                table: "Persons",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "LastLongitude",
                table: "Persons",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "LastSpeedKph",
                table: "Persons",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "LiveState",
                table: "Persons",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateTable(
                name: "PersonGpsTrackPoints",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PersonId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Latitude = table.Column<double>(type: "float", nullable: false),
                    Longitude = table.Column<double>(type: "float", nullable: false),
                    RecordedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    SpeedKph = table.Column<int>(type: "int", nullable: true),
                    HeadingDegrees = table.Column<double>(type: "float", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PersonGpsTrackPoints", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PersonGpsTrackPoints_Persons_PersonId",
                        column: x => x.PersonId,
                        principalTable: "Persons",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_PersonGpsTrackPoints_PersonId",
                table: "PersonGpsTrackPoints",
                column: "PersonId");

            migrationBuilder.CreateIndex(
                name: "IX_PersonGpsTrackPoints_TenantId_PersonId_RecordedAtUtc",
                table: "PersonGpsTrackPoints",
                columns: new[] { "TenantId", "PersonId", "RecordedAtUtc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PersonGpsTrackPoints");

            migrationBuilder.DropColumn(
                name: "IdleSinceUtc",
                table: "Persons");

            migrationBuilder.DropColumn(
                name: "InsideGeofenceId",
                table: "Persons");

            migrationBuilder.DropColumn(
                name: "LastBatteryPercent",
                table: "Persons");

            migrationBuilder.DropColumn(
                name: "LastGpsAtUtc",
                table: "Persons");

            migrationBuilder.DropColumn(
                name: "LastHeadingDegrees",
                table: "Persons");

            migrationBuilder.DropColumn(
                name: "LastLatitude",
                table: "Persons");

            migrationBuilder.DropColumn(
                name: "LastLongitude",
                table: "Persons");

            migrationBuilder.DropColumn(
                name: "LastSpeedKph",
                table: "Persons");

            migrationBuilder.DropColumn(
                name: "LiveState",
                table: "Persons");
        }
    }
}
