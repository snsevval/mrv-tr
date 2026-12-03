using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MrvTr.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ShipTypeEnglish : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // H15: gemi tipi THETIS'in sabit (İngilizce) listesinden — demo verisindeki Türkçe serbest metin düzeltilir
            migrationBuilder.Sql("UPDATE \"Ships\" SET \"ShipType\" = 'Container ship' WHERE \"ShipType\" = 'Konteyner gemisi';");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
        }
    }
}
