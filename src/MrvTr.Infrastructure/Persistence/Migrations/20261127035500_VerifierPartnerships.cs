using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MrvTr.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class VerifierPartnerships : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "VerifierPartnerships",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    CompanyId = table.Column<Guid>(type: "uuid", nullable: false),
                    CompanyRef = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    CompanyName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    VerifierId = table.Column<Guid>(type: "uuid", nullable: true),
                    VerifierNumber = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    VerifierName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    VerifierCountry = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Accreditation = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    Status = table.Column<int>(type: "integer", nullable: false),
                    RequestedByUserId = table.Column<string>(type: "character varying(450)", maxLength: 450, nullable: false),
                    RequestedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    RespondedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    NoticeDismissed = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_VerifierPartnerships", x => x.Id);
                    table.ForeignKey(
                        name: "FK_VerifierPartnerships_Organizations_CompanyId",
                        column: x => x.CompanyId,
                        principalTable: "Organizations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_VerifierPartnerships_Organizations_VerifierId",
                        column: x => x.VerifierId,
                        principalTable: "Organizations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_VerifierPartnerships_CompanyId_CompanyRef",
                table: "VerifierPartnerships",
                columns: new[] { "CompanyId", "CompanyRef" });

            migrationBuilder.CreateIndex(
                name: "IX_VerifierPartnerships_VerifierId_Status",
                table: "VerifierPartnerships",
                columns: new[] { "VerifierId", "Status" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "VerifierPartnerships");
        }
    }
}
