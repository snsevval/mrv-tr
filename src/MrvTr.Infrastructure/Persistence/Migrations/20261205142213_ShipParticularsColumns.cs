using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MrvTr.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ShipParticularsColumns : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ClassificationSociety",
                table: "Ships",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "Deadweight",
                table: "Ships",
                type: "numeric(12,2)",
                precision: 12,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "GrossTonnage",
                table: "Ships",
                type: "numeric(12,2)",
                precision: 12,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "HomePort",
                table: "Ships",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "IceClass",
                table: "Ships",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "OtherCharacteristics",
                table: "Ships",
                type: "character varying(4000)",
                maxLength: 4000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "OwnerAddress",
                table: "Ships",
                type: "character varying(400)",
                maxLength: 400,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "OwnerCity",
                table: "Ships",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "OwnerContactPerson",
                table: "Ships",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "OwnerCountry",
                table: "Ships",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "OwnerEmail",
                table: "Ships",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "OwnerName",
                table: "Ships",
                type: "character varying(400)",
                maxLength: 400,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "OwnerNumber",
                table: "Ships",
                type: "character varying(40)",
                maxLength: 40,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "OwnerPhone",
                table: "Ships",
                type: "character varying(80)",
                maxLength: 80,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "OwnerPrincipalPlaceOfBusiness",
                table: "Ships",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "OwnerTaxNumber",
                table: "Ships",
                type: "character varying(80)",
                maxLength: 80,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PortOfRegistry",
                table: "Ships",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PscShipType",
                table: "Ships",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TechnicalEfficiencyType",
                table: "Ships",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "TechnicalEfficiencyValue",
                table: "Ships",
                type: "numeric(12,4)",
                precision: 12,
                scale: 4,
                nullable: true);

            // Eski JSON'daki künye sütunlara aktarılır; sonra JSON sütunu kaldırılır. Hiçbir değer kaybolmaz: sayıya
            // çevrilemeyen tonaj / dedveyt / verimlilik ile tanınmayan verimlilik metni "Other characteristics"e not düşülür.
            migrationBuilder.Sql(BackfillSql);

            migrationBuilder.DropColumn(
                name: "ParticularsJson",
                table: "Ships");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ParticularsJson",
                table: "Ships",
                type: "text",
                nullable: true);

            migrationBuilder.Sql(RebuildJsonSql);

            migrationBuilder.DropColumn(
                name: "ClassificationSociety",
                table: "Ships");

            migrationBuilder.DropColumn(
                name: "Deadweight",
                table: "Ships");

            migrationBuilder.DropColumn(
                name: "GrossTonnage",
                table: "Ships");

            migrationBuilder.DropColumn(
                name: "HomePort",
                table: "Ships");

            migrationBuilder.DropColumn(
                name: "IceClass",
                table: "Ships");

            migrationBuilder.DropColumn(
                name: "OtherCharacteristics",
                table: "Ships");

            migrationBuilder.DropColumn(
                name: "OwnerAddress",
                table: "Ships");

            migrationBuilder.DropColumn(
                name: "OwnerCity",
                table: "Ships");

            migrationBuilder.DropColumn(
                name: "OwnerContactPerson",
                table: "Ships");

            migrationBuilder.DropColumn(
                name: "OwnerCountry",
                table: "Ships");

            migrationBuilder.DropColumn(
                name: "OwnerEmail",
                table: "Ships");

            migrationBuilder.DropColumn(
                name: "OwnerName",
                table: "Ships");

            migrationBuilder.DropColumn(
                name: "OwnerNumber",
                table: "Ships");

            migrationBuilder.DropColumn(
                name: "OwnerPhone",
                table: "Ships");

            migrationBuilder.DropColumn(
                name: "OwnerPrincipalPlaceOfBusiness",
                table: "Ships");

            migrationBuilder.DropColumn(
                name: "OwnerTaxNumber",
                table: "Ships");

            migrationBuilder.DropColumn(
                name: "PortOfRegistry",
                table: "Ships");

            migrationBuilder.DropColumn(
                name: "PscShipType",
                table: "Ships");

            migrationBuilder.DropColumn(
                name: "TechnicalEfficiencyType",
                table: "Ships");

            migrationBuilder.DropColumn(
                name: "TechnicalEfficiencyValue",
                table: "Ships");

        }
        private const string Num = @"'^[0-9]+(\.[0-9]+)?([eE][+]?[0-9]+)?$'";

        private static string Parsed(string col, int scale) =>
            $"CASE WHEN {col} ~ {Num} THEN CASE WHEN {col}::numeric <= 10000000 THEN round({col}::numeric, {scale}) END END";

        private static string Unparsed(string col, string label) =>
            // CASE koşulları sırayla değerlendirilir: sayı olmayan metin hiçbir zaman ::numeric'e çevrilmeye çalışılmaz
            $"CASE WHEN {col} IS NULL THEN NULL WHEN {col} !~ {Num} THEN '{label}: ' || {col} WHEN {col}::numeric > 10000000 THEN '{label}: ' || {col} END";

        private static readonly string BackfillSql = $$"""
            WITH src AS (
                SELECT "Id", "ParticularsJson"::jsonb AS p FROM "Ships" WHERE "ParticularsJson" IS NOT NULL
            ), f AS (
                SELECT "Id",
                    NULLIF(btrim(p->'ship'->>'psc'), '') AS psc,
                    NULLIF(btrim(p->'ship'->>'registry'), '') AS registry,
                    NULLIF(btrim(p->'ship'->>'home'), '') AS home,
                    NULLIF(btrim(p->'ship'->>'classSoc'), '') AS class_soc,
                    NULLIF(btrim(p->'ship'->>'ice'), '') AS ice,
                    NULLIF(btrim(p->'ship'->>'gt'), '') AS gt,
                    NULLIF(btrim(p->'ship'->>'dwt'), '') AS dwt,
                    NULLIF(btrim(p->'ship'->>'effType'), '') AS eff_type_raw,
                    NULLIF(btrim(p->'ship'->>'effValue'), '') AS eff_value_raw,
                    NULLIF(btrim(p->'ship'->>'eff'), '') AS eff,
                    NULLIF(btrim(p->'ship'->>'other'), '') AS other,
                    NULLIF(btrim(p->'owner'->>'number'), '') AS o_number,
                    NULLIF(btrim(p->'owner'->>'name'), '') AS o_name,
                    NULLIF(btrim(p->'owner'->>'tax'), '') AS o_tax,
                    NULLIF(btrim(p->'owner'->>'contact'), '') AS o_contact,
                    NULLIF(btrim(p->'owner'->>'email'), '') AS o_email,
                    NULLIF(btrim(p->'owner'->>'phone'), '') AS o_phone,
                    NULLIF(btrim(p->'owner'->>'address'), '') AS o_address,
                    NULLIF(btrim(p->'owner'->>'city'), '') AS o_city,
                    NULLIF(btrim(p->'owner'->>'country'), '') AS o_country,
                    NULLIF(btrim(p->'owner'->>'ppb'), '') AS o_ppb
                FROM src
            ), e AS (
                -- Verimlilik: türü / değeri ayrı alanlardan; yoksa eski "EEDI (5.12 …)" metninden
                SELECT f.*,
                    CASE WHEN eff_type_raw IN ('EIV', 'EEDI', 'EEXI') THEN eff_type_raw
                         WHEN eff_type_raw IS NULL AND eff_value_raw IS NULL THEN substring(eff from '^\s*(EIV|EEDI|EEXI)\M') END AS eff_type,
                    CASE WHEN eff_type_raw IS NOT NULL OR eff_value_raw IS NOT NULL THEN eff_value_raw
                         WHEN substring(eff from '^\s*(EIV|EEDI|EEXI)\M') IS NOT NULL THEN substring(eff from '([0-9]+(\.[0-9]+)?)') END AS eff_value
                FROM f
            )
            UPDATE "Ships" s SET
                "PscShipType" = left(e.psc, 200),
                "PortOfRegistry" = left(e.registry, 200),
                "HomePort" = left(e.home, 200),
                "ClassificationSociety" = left(e.class_soc, 200),
                "IceClass" = left(e.ice, 100),
                "GrossTonnage" = {{Parsed("e.gt", 2)}},
                "Deadweight" = {{Parsed("e.dwt", 2)}},
                "TechnicalEfficiencyType" = e.eff_type,
                "TechnicalEfficiencyValue" = {{Parsed("e.eff_value", 4)}},
                "OtherCharacteristics" = left(NULLIF(concat_ws(E'\n', e.other,
                    {{Unparsed("e.gt", "Gross tonnage")}},
                    {{Unparsed("e.dwt", "Deadweight")}},
                    {{Unparsed("e.eff_value", "Technical efficiency value")}},
                    CASE WHEN e.eff_type_raw IS NOT NULL AND e.eff_type IS NULL THEN 'Technical efficiency type: ' || e.eff_type_raw END,
                    CASE WHEN e.eff IS NOT NULL AND e.eff_type IS NULL THEN 'Technical efficiency: ' || e.eff END), ''), 4000),
                "OwnerNumber" = left(e.o_number, 40),
                "OwnerName" = left(e.o_name, 400),
                "OwnerTaxNumber" = left(e.o_tax, 80),
                "OwnerContactPerson" = left(e.o_contact, 200),
                "OwnerEmail" = left(e.o_email, 200),
                "OwnerPhone" = left(e.o_phone, 80),
                "OwnerAddress" = left(e.o_address, 400),
                "OwnerCity" = left(e.o_city, 200),
                "OwnerCountry" = left(e.o_country, 200),
                "OwnerPrincipalPlaceOfBusiness" = left(e.o_ppb, 200)
            FROM e WHERE s."Id" = e."Id";
            """;

        private const string RebuildJsonSql = """
            UPDATE "Ships" SET "ParticularsJson" = jsonb_build_object(
                'ship', jsonb_build_object(
                    'imo', "Imo", 'name', "Name", 'flag', coalesce("Flag", ''), 'type', coalesce("ShipType", ''),
                    'psc', coalesce("PscShipType", ''), 'registry', coalesce("PortOfRegistry", ''), 'home', coalesce("HomePort", ''),
                    'classSoc', coalesce("ClassificationSociety", ''), 'ice', coalesce("IceClass", ''),
                    'gt', coalesce(trim_scale("GrossTonnage")::text, ''), 'dwt', coalesce(trim_scale("Deadweight")::text, ''),
                    'effType', coalesce("TechnicalEfficiencyType", ''), 'effValue', coalesce(trim_scale("TechnicalEfficiencyValue")::text, ''),
                    'eff', CASE WHEN "TechnicalEfficiencyType" IS NOT NULL AND "TechnicalEfficiencyValue" IS NOT NULL
                        THEN "TechnicalEfficiencyType" || ' (' || trim_scale("TechnicalEfficiencyValue")::text || ' gCO₂/t·nm)' ELSE '' END,
                    'other', coalesce("OtherCharacteristics", '')),
                'owner', jsonb_build_object(
                    'number', coalesce("OwnerNumber", ''), 'name', coalesce("OwnerName", ''), 'tax', coalesce("OwnerTaxNumber", ''),
                    'contact', coalesce("OwnerContactPerson", ''), 'email', coalesce("OwnerEmail", ''), 'phone', coalesce("OwnerPhone", ''),
                    'address', coalesce("OwnerAddress", ''), 'city', coalesce("OwnerCity", ''), 'country', coalesce("OwnerCountry", ''),
                    'ppb', coalesce("OwnerPrincipalPlaceOfBusiness", '')))::text
            WHERE num_nonnulls("PscShipType", "PortOfRegistry", "HomePort", "ClassificationSociety", "IceClass", "GrossTonnage",
                "Deadweight", "TechnicalEfficiencyType", "TechnicalEfficiencyValue", "OtherCharacteristics", "OwnerNumber", "OwnerName",
                "OwnerTaxNumber", "OwnerContactPerson", "OwnerEmail", "OwnerPhone", "OwnerAddress", "OwnerCity", "OwnerCountry",
                "OwnerPrincipalPlaceOfBusiness") > 0;
            """;
    }
}
