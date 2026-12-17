using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Oip.Base.Data.Migrations.Postgres
{
    /// <inheritdoc />
    public partial class SitePalette_Postgres : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "PalettePreset",
                schema: "oip",
                table: "Customization",
                type: "character varying(128)",
                maxLength: 128,
                nullable: true,
                comment: "Published theme preset identifier for the site palette.");

            migrationBuilder.AddColumn<string>(
                name: "PalettePrimary",
                schema: "oip",
                table: "Customization",
                type: "character varying(128)",
                maxLength: 128,
                nullable: true,
                comment: "Published primary color identifier for the site palette.");

            migrationBuilder.AddColumn<string>(
                name: "PaletteSurface",
                schema: "oip",
                table: "Customization",
                type: "character varying(128)",
                maxLength: 128,
                nullable: true,
                comment: "Published surface color identifier for the site palette.");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "PalettePreset",
                schema: "oip",
                table: "Customization");

            migrationBuilder.DropColumn(
                name: "PalettePrimary",
                schema: "oip",
                table: "Customization");

            migrationBuilder.DropColumn(
                name: "PaletteSurface",
                schema: "oip",
                table: "Customization");
        }
    }
}
