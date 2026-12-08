using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MrvTr.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class RegimeProfileParameters : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "ApprovedAt",
                table: "RegimeProfiles",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LegalBasis",
                table: "RegimeProfiles",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ParametersJson",
                table: "RegimeProfiles",
                type: "jsonb",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "PreparedAt",
                table: "RegimeProfiles",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "RejectReason",
                table: "RegimeProfiles",
                type: "character varying(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Status",
                table: "RegimeProfiles",
                type: "integer",
                nullable: false,
                defaultValue: 4);

            // var olan profiller: bugünkü mevzuat değerleri profile yazılır (sonuçlar değişmez), durum onaylı bayrağından
            var parameters = MrvTr.Domain.Emissions.EmissionRules.Default.ToJson().Replace("'", "''");
            migrationBuilder.Sql($"UPDATE \"RegimeProfiles\" SET \"ParametersJson\" = '{parameters}'::jsonb WHERE \"ParametersJson\" IS NULL;");
            migrationBuilder.Sql("UPDATE \"RegimeProfiles\" SET \"Status\" = CASE WHEN \"Approved\" THEN 4 ELSE 1 END;");
            // tohum v1 profilleri AB MRV'nin başladığı 2018'den geçerli: önceki "en eski profile düş" davranışının yerine (aynı sonuç);
            // bundan önceki tarihler için kural sürümü yoktur
            migrationBuilder.Sql("UPDATE \"RegimeProfiles\" SET \"ValidFrom\" = DATE '2018-01-01' WHERE \"Version\" = 1 "
                + "AND \"RuleVersion\" IN ('MRV-2026.1', 'ETS-2026.1', 'DCS-2026.1') AND \"ValidFrom\" = DATE '2026-01-01';");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ApprovedAt",
                table: "RegimeProfiles");

            migrationBuilder.DropColumn(
                name: "LegalBasis",
                table: "RegimeProfiles");

            migrationBuilder.DropColumn(
                name: "ParametersJson",
                table: "RegimeProfiles");

            migrationBuilder.DropColumn(
                name: "PreparedAt",
                table: "RegimeProfiles");

            migrationBuilder.DropColumn(
                name: "RejectReason",
                table: "RegimeProfiles");

            migrationBuilder.DropColumn(
                name: "Status",
                table: "RegimeProfiles");
        }
    }
}
