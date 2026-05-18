using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FleetManagement.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddFleetJobActivities : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "FleetJobActivities",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FleetJobId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DriverId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Type = table.Column<int>(type: "int", nullable: false),
                    OccurredAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Latitude = table.Column<double>(type: "float", nullable: true),
                    Longitude = table.Column<double>(type: "float", nullable: true),
                    PreviousStatus = table.Column<int>(type: "int", nullable: true),
                    NewStatus = table.Column<int>(type: "int", nullable: true),
                    NoteText = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: true),
                    MediaUrl = table.Column<string>(type: "nvarchar(1024)", maxLength: 1024, nullable: true),
                    MediaMimeType = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true),
                    OriginalFileName = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FleetJobActivities", x => x.Id);
                    table.ForeignKey(
                        name: "FK_FleetJobActivities_Drivers_DriverId",
                        column: x => x.DriverId,
                        principalTable: "Drivers",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_FleetJobActivities_FleetJobs_FleetJobId",
                        column: x => x.FleetJobId,
                        principalTable: "FleetJobs",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_FleetJobActivities_DriverId",
                table: "FleetJobActivities",
                column: "DriverId");

            migrationBuilder.CreateIndex(
                name: "IX_FleetJobActivities_FleetJobId",
                table: "FleetJobActivities",
                column: "FleetJobId");

            migrationBuilder.CreateIndex(
                name: "IX_FleetJobActivities_TenantId_FleetJobId_OccurredAtUtc",
                table: "FleetJobActivities",
                columns: new[] { "TenantId", "FleetJobId", "OccurredAtUtc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "FleetJobActivities");
        }
    }
}
