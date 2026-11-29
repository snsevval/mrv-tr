using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MrvTr.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class VerifierProfile : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "AccreditationNumber",
                table: "Organizations",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Address",
                table: "Organizations",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "City",
                table: "Organizations",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Country",
                table: "Organizations",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Nab",
                table: "Organizations",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PrincipalPlaceOfBusiness",
                table: "Organizations",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            // Örnek doğrulayıcının künyesi (THETIS Verifier sekmesi) — yalnız boşsa
            migrationBuilder.Sql("""
                UPDATE "Organizations" SET "ImoCompanyNumber" = COALESCE("ImoCompanyNumber", '343'),
                  "Address" = 'Rıhtım Caddesi 15, Karaköy', "City" = 'İstanbul', "Country" = 'Türkiye',
                  "PrincipalPlaceOfBusiness" = 'worldwide', "Nab" = 'TÜRKAK', "AccreditationNumber" = 'AB-0343-DOG'
                WHERE "Name" = 'Örnek Doğrulama Kuruluşu' AND "Address" IS NULL;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "AccreditationNumber",
                table: "Organizations");

            migrationBuilder.DropColumn(
                name: "Address",
                table: "Organizations");

            migrationBuilder.DropColumn(
                name: "City",
                table: "Organizations");

            migrationBuilder.DropColumn(
                name: "Country",
                table: "Organizations");

            migrationBuilder.DropColumn(
                name: "Nab",
                table: "Organizations");

            migrationBuilder.DropColumn(
                name: "PrincipalPlaceOfBusiness",
                table: "Organizations");
        }
    }
}
