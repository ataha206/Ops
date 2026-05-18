using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FleetManagement.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddTelematicsImeiToVehicle : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "TelematicsImei",
                table: "Vehicles",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Vehicles_TelematicsImei",
                table: "Vehicles",
                column: "TelematicsImei",
                unique: true,
                filter: "[TelematicsImei] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Vehicles_TelematicsImei",
                table: "Vehicles");

            migrationBuilder.DropColumn(
                name: "TelematicsImei",
                table: "Vehicles");
        }
    }
}
