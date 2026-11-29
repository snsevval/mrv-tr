using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MrvTr.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class EmissionSourceDetails : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "IdentificationNumber",
                table: "EmissionSources",
                type: "character varying(100)",
                maxLength: 100,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<int>(
                name: "InstallYear",
                table: "EmissionSources",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Name",
                table: "EmissionSources",
                type: "character varying(200)",
                maxLength: 200,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<decimal>(
                name: "RatingPower",
                table: "EmissionSources",
                type: "numeric(12,2)",
                precision: 12,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "Sfoc",
                table: "EmissionSources",
                type: "numeric(10,2)",
                precision: 10,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SourceType",
                table: "EmissionSources",
                type: "character varying(100)",
                maxLength: 100,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "UncertaintyBasis",
                table: "EmissionSources",
                type: "character varying(100)",
                maxLength: 100,
                nullable: false,
                defaultValue: "");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "IdentificationNumber",
                table: "EmissionSources");

            migrationBuilder.DropColumn(
                name: "InstallYear",
                table: "EmissionSources");

            migrationBuilder.DropColumn(
                name: "Name",
                table: "EmissionSources");

            migrationBuilder.DropColumn(
                name: "RatingPower",
                table: "EmissionSources");

            migrationBuilder.DropColumn(
                name: "Sfoc",
                table: "EmissionSources");

            migrationBuilder.DropColumn(
                name: "SourceType",
                table: "EmissionSources");

            migrationBuilder.DropColumn(
                name: "UncertaintyBasis",
                table: "EmissionSources");
        }
    }
}
