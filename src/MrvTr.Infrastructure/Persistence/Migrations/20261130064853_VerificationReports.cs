using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MrvTr.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class VerificationReports : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "VerificationReports",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ReportId = table.Column<Guid>(type: "uuid", nullable: false),
                    Version = table.Column<int>(type: "integer", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    EntityName = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    EditedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    EditedBy = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    ErStatus = table.Column<int>(type: "integer", nullable: false),
                    Status = table.Column<int>(type: "integer", nullable: false),
                    MpReference = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    MpNotInThetis = table.Column<bool>(type: "boolean", nullable: false),
                    ErReference = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    VrDate = table.Column<DateOnly>(type: "date", nullable: false),
                    VrSignatory = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    StandardsUsed = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    DocIssueDate = table.Column<DateOnly>(type: "date", nullable: true),
                    DocExpiryDate = table.Column<DateOnly>(type: "date", nullable: true),
                    DocSignatory = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    Observations = table.Column<string>(type: "text", nullable: true),
                    AllIssues = table.Column<string>(type: "text", nullable: true),
                    Procedures = table.Column<string>(type: "text", nullable: true),
                    Changes = table.Column<string>(type: "text", nullable: true),
                    VerificationStatement = table.Column<string>(type: "text", nullable: true),
                    Uncorrected = table.Column<string>(type: "text", nullable: true),
                    Recommendations = table.Column<string>(type: "text", nullable: true),
                    Misstatements = table.Column<int>(type: "integer", nullable: false),
                    NonConformities = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_VerificationReports", x => x.Id);
                    table.ForeignKey(
                        name: "FK_VerificationReports_EmissionReports_ReportId",
                        column: x => x.ReportId,
                        principalTable: "EmissionReports",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_VerificationReports_ReportId_Version",
                table: "VerificationReports",
                columns: new[] { "ReportId", "Version" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "VerificationReports");
        }
    }
}
