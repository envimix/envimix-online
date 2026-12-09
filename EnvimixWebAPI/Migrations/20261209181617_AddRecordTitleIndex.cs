using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EnvimixWebAPI.Migrations
{
    /// <inheritdoc />
    public partial class AddRecordTitleIndex : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // create before dropping: MySQL requires an index on TitleId for its foreign key at all times
            migrationBuilder.CreateIndex(
                name: "IX_Records_TitleId_UserId_Removed",
                table: "Records",
                columns: new[] { "TitleId", "UserId", "Removed" });

            migrationBuilder.DropIndex(
                name: "IX_Records_TitleId",
                table: "Records");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "IX_Records_TitleId",
                table: "Records",
                column: "TitleId");

            migrationBuilder.DropIndex(
                name: "IX_Records_TitleId_UserId_Removed",
                table: "Records");
        }
    }
}
