using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FleetManagement.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddFuelStationsInvoicesAndLogLinks : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<decimal>(
                name: "Liters",
                table: "FuelLogs",
                type: "decimal(18,4)",
                precision: 18,
                scale: 4,
                nullable: false,
                oldClrType: typeof(decimal),
                oldType: "decimal(18,2)");

            migrationBuilder.AlterColumn<decimal>(
                name: "Cost",
                table: "FuelLogs",
                type: "decimal(18,4)",
                precision: 18,
                scale: 4,
                nullable: false,
                oldClrType: typeof(decimal),
                oldType: "decimal(18,2)");

            migrationBuilder.AddColumn<Guid>(
                name: "FuelInvoiceId",
                table: "FuelLogs",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "FuelStationId",
                table: "FuelLogs",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Notes",
                table: "FuelLogs",
                type: "nvarchar(2000)",
                maxLength: 2000,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "FuelInvoices",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    InvoiceNumber = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    SupplierName = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    IssuedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    TotalAmount = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: false),
                    Notes = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FuelInvoices", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "FuelStations",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                    Address = table.Column<string>(type: "nvarchar(512)", maxLength: 512, nullable: true),
                    Notes = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FuelStations", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_FuelLogs_FuelInvoiceId",
                table: "FuelLogs",
                column: "FuelInvoiceId");

            migrationBuilder.CreateIndex(
                name: "IX_FuelLogs_FuelStationId",
                table: "FuelLogs",
                column: "FuelStationId");

            migrationBuilder.CreateIndex(
                name: "IX_FuelInvoices_TenantId_InvoiceNumber",
                table: "FuelInvoices",
                columns: new[] { "TenantId", "InvoiceNumber" });

            migrationBuilder.CreateIndex(
                name: "IX_FuelStations_TenantId_Name",
                table: "FuelStations",
                columns: new[] { "TenantId", "Name" });

            migrationBuilder.AddForeignKey(
                name: "FK_FuelLogs_FuelInvoices_FuelInvoiceId",
                table: "FuelLogs",
                column: "FuelInvoiceId",
                principalTable: "FuelInvoices",
                principalColumn: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_FuelLogs_FuelStations_FuelStationId",
                table: "FuelLogs",
                column: "FuelStationId",
                principalTable: "FuelStations",
                principalColumn: "Id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_FuelLogs_FuelInvoices_FuelInvoiceId",
                table: "FuelLogs");

            migrationBuilder.DropForeignKey(
                name: "FK_FuelLogs_FuelStations_FuelStationId",
                table: "FuelLogs");

            migrationBuilder.DropTable(
                name: "FuelInvoices");

            migrationBuilder.DropTable(
                name: "FuelStations");

            migrationBuilder.DropIndex(
                name: "IX_FuelLogs_FuelInvoiceId",
                table: "FuelLogs");

            migrationBuilder.DropIndex(
                name: "IX_FuelLogs_FuelStationId",
                table: "FuelLogs");

            migrationBuilder.DropColumn(
                name: "FuelInvoiceId",
                table: "FuelLogs");

            migrationBuilder.DropColumn(
                name: "FuelStationId",
                table: "FuelLogs");

            migrationBuilder.DropColumn(
                name: "Notes",
                table: "FuelLogs");

            migrationBuilder.AlterColumn<decimal>(
                name: "Liters",
                table: "FuelLogs",
                type: "decimal(18,2)",
                nullable: false,
                oldClrType: typeof(decimal),
                oldType: "decimal(18,4)",
                oldPrecision: 18,
                oldScale: 4);

            migrationBuilder.AlterColumn<decimal>(
                name: "Cost",
                table: "FuelLogs",
                type: "decimal(18,2)",
                nullable: false,
                oldClrType: typeof(decimal),
                oldType: "decimal(18,4)",
                oldPrecision: 18,
                oldScale: 4);
        }
    }
}
