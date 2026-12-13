using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TravelBook.MigrationsLocal
{
    /// <inheritdoc />
    public partial class AddVideoPathToTraditions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "VideoPath",
                table: "Traditions",
                type: "TEXT",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "VideoPath",
                table: "Traditions");
        }
    }
}
