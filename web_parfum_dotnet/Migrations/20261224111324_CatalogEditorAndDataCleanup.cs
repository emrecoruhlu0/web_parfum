using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace WebParfum.Migrations
{
    /// <inheritdoc />
    public partial class CatalogEditorAndDataCleanup : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IsEditor",
                table: "Users",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "SourceKey",
                table: "Perfumes",
                type: "text",
                nullable: true);

            // Kullanıcı adına bağlı eski editör yetkisini tek seferlik DB alanına taşır.
            migrationBuilder.Sql("""
UPDATE "Users" SET "IsEditor" = true WHERE "Username" = 'vegbby';
""");

            // Slug biçiminde girilmiş ad/markalar (eskiden her açılışta çalışıyordu).
            migrationBuilder.Sql("""
UPDATE "Perfumes"
SET "Name" = initcap(trim(regexp_replace("Name", '[-_]+', ' ', 'g')))
WHERE "Name" ~ '^[a-z0-9_-]+$' AND "Name" ~ '[a-z]';
UPDATE "Perfumes"
SET "Brand" = initcap(trim(regexp_replace("Brand", '[-_]+', ' ', 'g')))
WHERE "Brand" ~ '^[a-z0-9_-]+$' AND "Brand" ~ '[a-z]';
""");

            // Cinsiyet ve akor yazımlarını teke indirir; 5'ten büyük puanlar
            // Parfumo'nun 10'luk ölçeğindendir.
            migrationBuilder.Sql("""
UPDATE "Perfumes"
SET "Gender" = CASE lower("Gender")
        WHEN 'female' THEN 'women' WHEN 'women' THEN 'women'
        WHEN 'male' THEN 'men' WHEN 'men' THEN 'men'
        WHEN 'unisex' THEN 'unisex'
        WHEN 'home' THEN NULL WHEN 'gourmand' THEN NULL WHEN 'target audience' THEN NULL
        ELSE "Gender" END,
    "Accord1" = lower("Accord1"),
    "Accord2" = lower("Accord2"),
    "Accord3" = lower("Accord3"),
    "Accord4" = lower("Accord4"),
    "Accord5" = lower("Accord5"),
    "RatingValue" = CASE WHEN "RatingValue" > 5 THEN "RatingValue" / 2 ELSE "RatingValue" END
WHERE "RatingValue" > 5
   OR "Gender" NOT IN ('women', 'men', 'unisex')
   OR "Accord1" <> lower("Accord1")
   OR "Accord2" <> lower("Accord2")
   OR "Accord3" <> lower("Accord3")
   OR "Accord4" <> lower("Accord4")
   OR "Accord5" <> lower("Accord5");
""");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "IsEditor",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "SourceKey",
                table: "Perfumes");
        }
    }
}
