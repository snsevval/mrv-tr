using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MrvTr.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class VoyageDataVersion : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ChangeReason",
                table: "Voyages",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "DataVersion",
                table: "Voyages",
                type: "integer",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.AddColumn<DateTime>(
                name: "UpdatedAt",
                table: "Voyages",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "LineNo",
                table: "FuelEntries",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<bool>(
                name: "IsCurrent",
                table: "CalculationRecords",
                type: "boolean",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "SupersededAt",
                table: "CalculationRecords",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "VoyageDataVersion",
                table: "CalculationRecords",
                type: "integer",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.CreateIndex(
                name: "IX_CalculationRecords_Current",
                table: "CalculationRecords",
                columns: new[] { "VoyageId", "Regime" },
                unique: true,
                filter: "\"IsCurrent\"");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_CalculationRecords_Current",
                table: "CalculationRecords");

            migrationBuilder.DropColumn(
                name: "ChangeReason",
                table: "Voyages");

            migrationBuilder.DropColumn(
                name: "DataVersion",
                table: "Voyages");

            migrationBuilder.DropColumn(
                name: "UpdatedAt",
                table: "Voyages");

            migrationBuilder.DropColumn(
                name: "LineNo",
                table: "FuelEntries");

            migrationBuilder.DropColumn(
                name: "IsCurrent",
                table: "CalculationRecords");

            migrationBuilder.DropColumn(
                name: "SupersededAt",
                table: "CalculationRecords");

            migrationBuilder.DropColumn(
                name: "VoyageDataVersion",
                table: "CalculationRecords");
        }
    }
}
