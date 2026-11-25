using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MrvTr.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class TraceableCalculation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "InputSnapshots",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Payload = table.Column<string>(type: "text", nullable: false),
                    Hash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    CapturedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InputSnapshots", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "RegimeProfiles",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Regime = table.Column<int>(type: "integer", nullable: false),
                    Version = table.Column<int>(type: "integer", nullable: false),
                    RuleVersion = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    MethodVersion = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    FactorSource = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    GwpCh4 = table.Column<decimal>(type: "numeric(8,2)", precision: 8, scale: 2, nullable: false),
                    GwpN2o = table.Column<decimal>(type: "numeric(8,2)", precision: 8, scale: 2, nullable: false),
                    ValidFrom = table.Column<DateOnly>(type: "date", nullable: false),
                    ValidTo = table.Column<DateOnly>(type: "date", nullable: true),
                    PreparedBy = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    ApprovedBy = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    Approved = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RegimeProfiles", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "CalculationRecords",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    VoyageId = table.Column<Guid>(type: "uuid", nullable: false),
                    Regime = table.Column<int>(type: "integer", nullable: false),
                    RegimeProfileId = table.Column<Guid>(type: "uuid", nullable: false),
                    InputSnapshotId = table.Column<Guid>(type: "uuid", nullable: false),
                    Period = table.Column<int>(type: "integer", nullable: false),
                    Total = table.Column<decimal>(type: "numeric(18,6)", precision: 18, scale: 6, nullable: false),
                    ScopeNote = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    ComputedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CalculationRecords", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CalculationRecords_InputSnapshots_InputSnapshotId",
                        column: x => x.InputSnapshotId,
                        principalTable: "InputSnapshots",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CalculationRecords_RegimeProfiles_RegimeProfileId",
                        column: x => x.RegimeProfileId,
                        principalTable: "RegimeProfiles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CalculationRecords_Voyages_VoyageId",
                        column: x => x.VoyageId,
                        principalTable: "Voyages",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CalculationRecords_InputSnapshotId",
                table: "CalculationRecords",
                column: "InputSnapshotId");

            migrationBuilder.CreateIndex(
                name: "IX_CalculationRecords_RegimeProfileId",
                table: "CalculationRecords",
                column: "RegimeProfileId");

            migrationBuilder.CreateIndex(
                name: "IX_CalculationRecords_VoyageId_Regime",
                table: "CalculationRecords",
                columns: new[] { "VoyageId", "Regime" });

            migrationBuilder.CreateIndex(
                name: "IX_RegimeProfiles_Regime_Version",
                table: "RegimeProfiles",
                columns: new[] { "Regime", "Version" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CalculationRecords");

            migrationBuilder.DropTable(
                name: "InputSnapshots");

            migrationBuilder.DropTable(
                name: "RegimeProfiles");
        }
    }
}
