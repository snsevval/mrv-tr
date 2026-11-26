using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MrvTr.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class MeasurementEquipment : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "MeasurementEquipment",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    EmissionReportId = table.Column<Guid>(type: "uuid", nullable: true),
                    MonitoringPlanId = table.Column<Guid>(type: "uuid", nullable: true),
                    Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    AppliedTo = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    TechnicalDescription = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MeasurementEquipment", x => x.Id);
                    table.CheckConstraint("CK_MeasurementEquipment_OneOwner", "(\"EmissionReportId\" IS NULL) <> (\"MonitoringPlanId\" IS NULL)");
                    table.ForeignKey(
                        name: "FK_MeasurementEquipment_EmissionReports_EmissionReportId",
                        column: x => x.EmissionReportId,
                        principalTable: "EmissionReports",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_MeasurementEquipment_MonitoringPlans_MonitoringPlanId",
                        column: x => x.MonitoringPlanId,
                        principalTable: "MonitoringPlans",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_MeasurementEquipment_EmissionReportId",
                table: "MeasurementEquipment",
                column: "EmissionReportId");

            migrationBuilder.CreateIndex(
                name: "IX_MeasurementEquipment_MonitoringPlanId",
                table: "MeasurementEquipment",
                column: "MonitoringPlanId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "MeasurementEquipment");
        }
    }
}
