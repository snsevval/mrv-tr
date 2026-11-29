using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MrvTr.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class LegalScopeResponsibility : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "Scope",
                table: "ResponsibilityPeriods",
                type: "integer",
                nullable: false,
                defaultValue: 1);

            // Mevcut dönemler MRV/ETS kapsamında kalır; aynı şirket FuelEU kapsamını da üstlenmiş sayılır (davranış değişmez)
            migrationBuilder.Sql("""
                INSERT INTO "ResponsibilityPeriods" ("Id", "ShipId", "CompanyId", "StartDate", "EndDate", "Scope")
                SELECT gen_random_uuid(), "ShipId", "CompanyId", "StartDate", "EndDate", 2
                FROM "ResponsibilityPeriods" WHERE "Scope" = 1;
                """);

            migrationBuilder.CreateIndex(
                name: "IX_ResponsibilityPeriods_ShipId_Scope",
                table: "ResponsibilityPeriods",
                columns: new[] { "ShipId", "Scope" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""DELETE FROM "ResponsibilityPeriods" WHERE "Scope" = 2;""");

            migrationBuilder.DropIndex(
                name: "IX_ResponsibilityPeriods_ShipId_Scope",
                table: "ResponsibilityPeriods");

            migrationBuilder.DropColumn(
                name: "Scope",
                table: "ResponsibilityPeriods");
        }
    }
}
