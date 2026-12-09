using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MrvTr.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class FuelStockAndVoyageDrafts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "VoyageNo",
                table: "Voyages",
                type: "character varying(30)",
                maxLength: 30,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "BunkerDeliveries",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ShipId = table.Column<Guid>(type: "uuid", nullable: false),
                    CompanyId = table.Column<Guid>(type: "uuid", nullable: false),
                    DeliveredAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    PortLocode = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    FuelKey = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    MassTonnes = table.Column<decimal>(type: "numeric(14,4)", precision: 14, scale: 4, nullable: false),
                    DocumentNo = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BunkerDeliveries", x => x.Id);
                    table.ForeignKey(
                        name: "FK_BunkerDeliveries_Organizations_CompanyId",
                        column: x => x.CompanyId,
                        principalTable: "Organizations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_BunkerDeliveries_Ships_ShipId",
                        column: x => x.ShipId,
                        principalTable: "Ships",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "TankSoundings",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ShipId = table.Column<Guid>(type: "uuid", nullable: false),
                    CompanyId = table.Column<Guid>(type: "uuid", nullable: false),
                    MeasuredAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    FuelKey = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    RobTonnes = table.Column<decimal>(type: "numeric(14,4)", precision: 14, scale: 4, nullable: false),
                    Source = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Reference = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TankSoundings", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TankSoundings_Organizations_CompanyId",
                        column: x => x.CompanyId,
                        principalTable: "Organizations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TankSoundings_Ships_ShipId",
                        column: x => x.ShipId,
                        principalTable: "Ships",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "VoyageDrafts",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ShipId = table.Column<Guid>(type: "uuid", nullable: false),
                    CompanyId = table.Column<Guid>(type: "uuid", nullable: false),
                    VoyageNo = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    Connection = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Simulated = table.Column<bool>(type: "boolean", nullable: false),
                    ReceivedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    Status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    PreparedByUserId = table.Column<string>(type: "text", nullable: true),
                    PreparedByName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    ApprovedByUserId = table.Column<string>(type: "text", nullable: true),
                    ApprovedByName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    ApprovedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    VoyageId = table.Column<Guid>(type: "uuid", nullable: true),
                    PortStayId = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_VoyageDrafts", x => x.Id);
                    table.ForeignKey(
                        name: "FK_VoyageDrafts_Organizations_CompanyId",
                        column: x => x.CompanyId,
                        principalTable: "Organizations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_VoyageDrafts_Ships_ShipId",
                        column: x => x.ShipId,
                        principalTable: "Ships",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "VoyageDraftFields",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    VoyageDraftId = table.Column<Guid>(type: "uuid", nullable: false),
                    Key = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    LineNo = table.Column<int>(type: "integer", nullable: false),
                    Value = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: true),
                    Source = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    SourceDetail = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    Status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_VoyageDraftFields", x => x.Id);
                    table.ForeignKey(
                        name: "FK_VoyageDraftFields_VoyageDrafts_VoyageDraftId",
                        column: x => x.VoyageDraftId,
                        principalTable: "VoyageDrafts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_BunkerDeliveries_CompanyId",
                table: "BunkerDeliveries",
                column: "CompanyId");

            migrationBuilder.CreateIndex(
                name: "IX_BunkerDeliveries_ShipId_DeliveredAt",
                table: "BunkerDeliveries",
                columns: new[] { "ShipId", "DeliveredAt" });

            migrationBuilder.CreateIndex(
                name: "IX_TankSoundings_CompanyId",
                table: "TankSoundings",
                column: "CompanyId");

            migrationBuilder.CreateIndex(
                name: "IX_TankSoundings_ShipId_MeasuredAt",
                table: "TankSoundings",
                columns: new[] { "ShipId", "MeasuredAt" });

            migrationBuilder.CreateIndex(
                name: "IX_VoyageDraftFields_VoyageDraftId",
                table: "VoyageDraftFields",
                column: "VoyageDraftId");

            migrationBuilder.CreateIndex(
                name: "IX_VoyageDrafts_CompanyId_Status",
                table: "VoyageDrafts",
                columns: new[] { "CompanyId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_VoyageDrafts_ShipId",
                table: "VoyageDrafts",
                column: "ShipId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "BunkerDeliveries");

            migrationBuilder.DropTable(
                name: "TankSoundings");

            migrationBuilder.DropTable(
                name: "VoyageDraftFields");

            migrationBuilder.DropTable(
                name: "VoyageDrafts");

            migrationBuilder.DropColumn(
                name: "VoyageNo",
                table: "Voyages");
        }
    }
}
