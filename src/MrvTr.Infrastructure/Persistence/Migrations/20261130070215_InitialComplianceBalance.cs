using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MrvTr.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InitialComplianceBalance : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Auditors",
                table: "VerificationReports",
                type: "character varying(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LeadAuditor",
                table: "VerificationReports",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "IcbInputsJson",
                table: "EmissionReports",
                type: "text",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "InitialComplianceBalances",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ReportId = table.Column<Guid>(type: "uuid", nullable: false),
                    Version = table.Column<int>(type: "integer", nullable: false),
                    Partial = table.Column<bool>(type: "boolean", nullable: false),
                    Period = table.Column<int>(type: "integer", nullable: false),
                    Status = table.Column<int>(type: "integer", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    EntityName = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    Observations = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    GhgIntensity = table.Column<double>(type: "double precision", nullable: false),
                    EnergyExclOps = table.Column<double>(type: "double precision", nullable: false),
                    EnergyRfnbo = table.Column<double>(type: "double precision", nullable: false),
                    EnergyOps = table.Column<double>(type: "double precision", nullable: false),
                    EnergySse = table.Column<double>(type: "double precision", nullable: false),
                    Icb = table.Column<double>(type: "double precision", nullable: false),
                    BankedSurplus = table.Column<double>(type: "double precision", nullable: false),
                    AdvanceSurplus = table.Column<double>(type: "double precision", nullable: false),
                    PenaltyYears = table.Column<int>(type: "integer", nullable: false),
                    NonCompliantPortCalls = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InitialComplianceBalances", x => x.Id);
                    table.ForeignKey(
                        name: "FK_InitialComplianceBalances_EmissionReports_ReportId",
                        column: x => x.ReportId,
                        principalTable: "EmissionReports",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_InitialComplianceBalances_ReportId_Version",
                table: "InitialComplianceBalances",
                columns: new[] { "ReportId", "Version" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "InitialComplianceBalances");

            migrationBuilder.DropColumn(
                name: "Auditors",
                table: "VerificationReports");

            migrationBuilder.DropColumn(
                name: "LeadAuditor",
                table: "VerificationReports");

            migrationBuilder.DropColumn(
                name: "IcbInputsJson",
                table: "EmissionReports");
        }
    }
}
