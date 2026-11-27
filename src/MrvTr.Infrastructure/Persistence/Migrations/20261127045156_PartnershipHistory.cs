using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MrvTr.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class PartnershipHistory : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "AccreditationNumber",
                table: "VerifierPartnerships",
                type: "character varying(40)",
                maxLength: 40,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "CompanyCountry",
                table: "VerifierPartnerships",
                type: "character varying(100)",
                maxLength: 100,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "CompanyNumber",
                table: "VerifierPartnerships",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "Nab",
                table: "VerifierPartnerships",
                type: "character varying(200)",
                maxLength: 200,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "Observation",
                table: "VerifierPartnerships",
                type: "character varying(1000)",
                maxLength: 1000,
                nullable: false,
                defaultValue: "");

            migrationBuilder.CreateTable(
                name: "VerifierPartnershipEvents",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    PartnershipId = table.Column<Guid>(type: "uuid", nullable: false),
                    At = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UserId = table.Column<string>(type: "character varying(450)", maxLength: 450, nullable: false),
                    UserName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Entity = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Action = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Status = table.Column<int>(type: "integer", nullable: false),
                    Observation = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_VerifierPartnershipEvents", x => x.Id);
                    table.ForeignKey(
                        name: "FK_VerifierPartnershipEvents_VerifierPartnerships_PartnershipId",
                        column: x => x.PartnershipId,
                        principalTable: "VerifierPartnerships",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_VerifierPartnershipEvents_PartnershipId_At",
                table: "VerifierPartnershipEvents",
                columns: new[] { "PartnershipId", "At" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "VerifierPartnershipEvents");

            migrationBuilder.DropColumn(
                name: "AccreditationNumber",
                table: "VerifierPartnerships");

            migrationBuilder.DropColumn(
                name: "CompanyCountry",
                table: "VerifierPartnerships");

            migrationBuilder.DropColumn(
                name: "CompanyNumber",
                table: "VerifierPartnerships");

            migrationBuilder.DropColumn(
                name: "Nab",
                table: "VerifierPartnerships");

            migrationBuilder.DropColumn(
                name: "Observation",
                table: "VerifierPartnerships");
        }
    }
}
