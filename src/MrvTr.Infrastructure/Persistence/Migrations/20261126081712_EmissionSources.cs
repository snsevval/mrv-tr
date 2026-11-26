using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MrvTr.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class EmissionSources : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "EmissionSources",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    EmissionReportId = table.Column<Guid>(type: "uuid", nullable: true),
                    MonitoringPlanId = table.Column<Guid>(type: "uuid", nullable: true),
                    Number = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Identification = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    SourceClass = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    FuelTypes = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    MonitoringMethod = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    EquipmentDescription = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    Uncertainty = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    TechnicalDescription = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EmissionSources", x => x.Id);
                    table.CheckConstraint("CK_EmissionSources_OneOwner", "(\"EmissionReportId\" IS NULL) <> (\"MonitoringPlanId\" IS NULL)");
                    table.ForeignKey(
                        name: "FK_EmissionSources_EmissionReports_EmissionReportId",
                        column: x => x.EmissionReportId,
                        principalTable: "EmissionReports",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_EmissionSources_MonitoringPlans_MonitoringPlanId",
                        column: x => x.MonitoringPlanId,
                        principalTable: "MonitoringPlans",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_EmissionSources_EmissionReportId",
                table: "EmissionSources",
                column: "EmissionReportId");

            migrationBuilder.CreateIndex(
                name: "IX_EmissionSources_MonitoringPlanId",
                table: "EmissionSources",
                column: "MonitoringPlanId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "EmissionSources");
        }
    }
}
