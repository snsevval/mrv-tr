using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MrvTr.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class VoyageLinkedFindings : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateOnly>(
                name: "DueDate",
                table: "ReportFindings",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ReportedByOrg",
                table: "ReportFindings",
                type: "character varying(256)",
                maxLength: 256,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ReportedByType",
                table: "ReportFindings",
                type: "character varying(30)",
                maxLength: 30,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "RequestedAction",
                table: "ReportFindings",
                type: "character varying(2000)",
                maxLength: 2000,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "VoyageId",
                table: "ReportFindings",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_ReportFindings_VoyageId",
                table: "ReportFindings",
                column: "VoyageId");

            migrationBuilder.AddForeignKey(
                name: "FK_ReportFindings_Voyages_VoyageId",
                table: "ReportFindings",
                column: "VoyageId",
                principalTable: "Voyages",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_ReportFindings_Voyages_VoyageId",
                table: "ReportFindings");

            migrationBuilder.DropIndex(
                name: "IX_ReportFindings_VoyageId",
                table: "ReportFindings");

            migrationBuilder.DropColumn(
                name: "DueDate",
                table: "ReportFindings");

            migrationBuilder.DropColumn(
                name: "ReportedByOrg",
                table: "ReportFindings");

            migrationBuilder.DropColumn(
                name: "ReportedByType",
                table: "ReportFindings");

            migrationBuilder.DropColumn(
                name: "RequestedAction",
                table: "ReportFindings");

            migrationBuilder.DropColumn(
                name: "VoyageId",
                table: "ReportFindings");
        }
    }
}
