using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MrvTr.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class DocumentStorage : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<byte[]>(
                name: "Content",
                table: "StoredDocuments",
                type: "bytea",
                nullable: true,
                oldClrType: typeof(byte[]),
                oldType: "bytea");

            migrationBuilder.AddColumn<string>(
                name: "Sha256",
                table: "StoredDocuments",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "StorageKey",
                table: "StoredDocuments",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_StoredDocuments_StorageKey",
                table: "StoredDocuments",
                column: "StorageKey",
                unique: true);

            // Mevcut belgelerin parmak izi (PostgreSQL 11+ sha256): bundan sonra her okumada doğrulanır
            migrationBuilder.Sql("""UPDATE "StoredDocuments" SET "Sha256" = encode(sha256("Content"), 'hex') WHERE "Content" IS NOT NULL;""");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // İçeriği dış depoda olan belge varken geri alınmaz: o belgeler veritabanında boş içerikle kalırdı (veri kaybı).
            migrationBuilder.Sql("""
                DO $$ BEGIN
                    IF EXISTS (SELECT 1 FROM "StoredDocuments" WHERE "Content" IS NULL) THEN
                        RAISE EXCEPTION 'Some documents are stored outside the database (StorageKey). Move them back before rolling back this migration.';
                    END IF;
                END $$;
                """);

            migrationBuilder.DropIndex(
                name: "IX_StoredDocuments_StorageKey",
                table: "StoredDocuments");

            migrationBuilder.DropColumn(
                name: "Sha256",
                table: "StoredDocuments");

            migrationBuilder.DropColumn(
                name: "StorageKey",
                table: "StoredDocuments");

            migrationBuilder.AlterColumn<byte[]>(
                name: "Content",
                table: "StoredDocuments",
                type: "bytea",
                nullable: false,
                defaultValue: new byte[0],
                oldClrType: typeof(byte[]),
                oldType: "bytea",
                oldNullable: true);
        }
    }
}
