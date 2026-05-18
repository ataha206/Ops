using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FleetManagement.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddDriverBehavior : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "DriverBehaviorDailySummaries",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DriverId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SummaryDateUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Score = table.Column<int>(type: "int", nullable: false),
                    OverspeedCount = table.Column<int>(type: "int", nullable: false),
                    HarshBrakingCount = table.Column<int>(type: "int", nullable: false),
                    HarshAccelerationCount = table.Column<int>(type: "int", nullable: false),
                    SharpCorneringCount = table.Column<int>(type: "int", nullable: false),
                    ExcessiveIdleSeconds = table.Column<int>(type: "int", nullable: false),
                    DistanceKm = table.Column<double>(type: "float", nullable: false),
                    DrivingTimeSeconds = table.Column<int>(type: "int", nullable: false),
                    GpsSampleCount = table.Column<int>(type: "int", nullable: false),
                    ComputedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DriverBehaviorDailySummaries", x => x.Id);
                    table.ForeignKey(
                        name: "FK_DriverBehaviorDailySummaries_Drivers_DriverId",
                        column: x => x.DriverId,
                        principalTable: "Drivers",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "DriverBehaviorAlerts",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DriverId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    VehicleId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AlertType = table.Column<int>(type: "int", nullable: false),
                    OccurredAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    SpeedKph = table.Column<int>(type: "int", nullable: true),
                    MetricValue = table.Column<double>(type: "float", nullable: true),
                    AcknowledgedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    AcknowledgedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DriverBehaviorAlerts", x => x.Id);
                    table.ForeignKey(
                        name: "FK_DriverBehaviorAlerts_Drivers_DriverId",
                        column: x => x.DriverId,
                        principalTable: "Drivers",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_DriverBehaviorAlerts_Vehicles_VehicleId",
                        column: x => x.VehicleId,
                        principalTable: "Vehicles",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateIndex(
                name: "IX_DriverBehaviorAlerts_DriverId",
                table: "DriverBehaviorAlerts",
                column: "DriverId");

            migrationBuilder.CreateIndex(
                name: "IX_DriverBehaviorAlerts_TenantId_DriverId_OccurredAtUtc",
                table: "DriverBehaviorAlerts",
                columns: new[] { "TenantId", "DriverId", "OccurredAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_DriverBehaviorAlerts_TenantId_OccurredAtUtc",
                table: "DriverBehaviorAlerts",
                columns: new[] { "TenantId", "OccurredAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_DriverBehaviorAlerts_VehicleId",
                table: "DriverBehaviorAlerts",
                column: "VehicleId");

            migrationBuilder.CreateIndex(
                name: "IX_DriverBehaviorDailySummaries_DriverId",
                table: "DriverBehaviorDailySummaries",
                column: "DriverId");

            migrationBuilder.CreateIndex(
                name: "IX_DriverBehaviorDailySummaries_TenantId_DriverId_SummaryDateUtc",
                table: "DriverBehaviorDailySummaries",
                columns: new[] { "TenantId", "DriverId", "SummaryDateUtc" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DriverBehaviorDailySummaries_TenantId_SummaryDateUtc",
                table: "DriverBehaviorDailySummaries",
                columns: new[] { "TenantId", "SummaryDateUtc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "DriverBehaviorAlerts");
            migrationBuilder.DropTable(name: "DriverBehaviorDailySummaries");
        }
    }
}
