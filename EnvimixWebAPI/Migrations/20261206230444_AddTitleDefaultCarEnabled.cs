using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EnvimixWebAPI.Migrations
{
    /// <inheritdoc />
    public partial class AddTitleDefaultCarEnabled : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "DefaultCarEnabled",
                table: "Titles",
                type: "tinyint(1)",
                nullable: false,
                defaultValue: true);

            // Nadeo Envimix was previously hardcoded to not have the default car
            migrationBuilder.Sql("UPDATE `Titles` SET `DefaultCarEnabled` = 0 WHERE `Id` = 'Nadeo_Envimix@bigbang1112';");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "DefaultCarEnabled",
                table: "Titles");
        }
    }
}
