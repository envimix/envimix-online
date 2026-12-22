using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EnvimixWebAPI.Migrations
{
    /// <inheritdoc />
    public partial class RemoveTitleDefaultCarEnabled : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // campaign maps without a campaign follow the main (unnamed) campaign, which may not have an entity yet
            migrationBuilder.Sql("""
                INSERT INTO `Campaigns` (`Name`, `TitlePackId`, `DefaultCarEnabled`)
                SELECT '', t.`Id`, 0
                FROM `Titles` t
                WHERE t.`DefaultCarEnabled` = 0
                    AND EXISTS (SELECT 1 FROM `Maps` m WHERE m.`TitlePackId` = t.`Id` AND m.`IsCampaignMap` AND m.`CampaignId` IS NULL)
                    AND NOT EXISTS (SELECT 1 FROM `Campaigns` c WHERE c.`TitlePackId` = t.`Id` AND c.`Name` = '');
                """);

            // titles with the default car disabled keep it disabled in all of their campaigns
            migrationBuilder.Sql("""
                UPDATE `Campaigns` c
                INNER JOIN `Titles` t ON t.`Id` = c.`TitlePackId`
                SET c.`DefaultCarEnabled` = 0
                WHERE t.`DefaultCarEnabled` = 0;
                """);

            migrationBuilder.DropColumn(
                name: "DefaultCarEnabled",
                table: "Titles");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "DefaultCarEnabled",
                table: "Titles",
                type: "tinyint(1)",
                nullable: false,
                defaultValue: true);
        }
    }
}
