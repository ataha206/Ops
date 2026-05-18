using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FleetManagement.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddDriverPersonLink : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "PersonId",
                table: "Drivers",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Drivers_PersonId",
                table: "Drivers",
                column: "PersonId");

            migrationBuilder.CreateIndex(
                name: "IX_Drivers_TenantId_PersonId",
                table: "Drivers",
                columns: new[] { "TenantId", "PersonId" },
                unique: true,
                filter: "[PersonId] IS NOT NULL");

            migrationBuilder.AddForeignKey(
                name: "FK_Drivers_Persons_PersonId",
                table: "Drivers",
                column: "PersonId",
                principalTable: "Persons",
                principalColumn: "Id",
                onDelete: ReferentialAction.NoAction);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Drivers_Persons_PersonId",
                table: "Drivers");

            migrationBuilder.DropIndex(
                name: "IX_Drivers_TenantId_PersonId",
                table: "Drivers");

            migrationBuilder.DropIndex(
                name: "IX_Drivers_PersonId",
                table: "Drivers");

            migrationBuilder.DropColumn(
                name: "PersonId",
                table: "Drivers");
        }
    }
}
