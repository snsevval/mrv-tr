using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MrvTr.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class VerifierAccreditations : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "VerifierAccreditations",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    VerifierId = table.Column<Guid>(type: "uuid", nullable: false),
                    Number = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Nab = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    AccreditationDate = table.Column<DateOnly>(type: "date", nullable: false),
                    Observations = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    Status = table.Column<int>(type: "integer", nullable: true),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    NotifiedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_VerifierAccreditations", x => x.Id);
                    table.ForeignKey(
                        name: "FK_VerifierAccreditations_Organizations_VerifierId",
                        column: x => x.VerifierId,
                        principalTable: "Organizations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "AccreditationStatusEvents",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    AccreditationId = table.Column<Guid>(type: "uuid", nullable: false),
                    At = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UserName = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    Entity = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    Status = table.Column<int>(type: "integer", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AccreditationStatusEvents", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AccreditationStatusEvents_VerifierAccreditations_Accreditat~",
                        column: x => x.AccreditationId,
                        principalTable: "VerifierAccreditations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AccreditationStatusEvents_AccreditationId",
                table: "AccreditationStatusEvents",
                column: "AccreditationId");

            migrationBuilder.CreateIndex(
                name: "IX_VerifierAccreditations_VerifierId_IsActive",
                table: "VerifierAccreditations",
                columns: new[] { "VerifierId", "IsActive" });

            // mevcut akredite (Yetkili) doğrulayıcılar: Accredited, aktif akreditasyon kaydı
            migrationBuilder.Sql("""
                INSERT INTO "VerifierAccreditations" ("Id","VerifierId","Number","Nab","AccreditationDate","Observations","Status","IsActive","CreatedAt","NotifiedAt")
                SELECT gen_random_uuid(), o."Id", o."AccreditationNumber", o."Nab", CURRENT_DATE, NULL, 1, TRUE, now(), now()
                FROM "Organizations" o
                WHERE o."Type" = 2 AND coalesce(o."Nab", '') <> '' AND coalesce(o."AccreditationNumber", '') <> '';
                INSERT INTO "AccreditationStatusEvents" ("Id","AccreditationId","At","UserName","Entity","Status")
                SELECT gen_random_uuid(), a."Id", now(), 'Sistem Yöneticisi', 'System Admin', 1 FROM "VerifierAccreditations" a;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AccreditationStatusEvents");

            migrationBuilder.DropTable(
                name: "VerifierAccreditations");
        }
    }
}
