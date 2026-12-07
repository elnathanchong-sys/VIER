using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace VIER.Migrations.DBMigrations
{
    /// <inheritdoc />
    public partial class AddLostItemDescriptionAndImage : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Description",
                table: "LostItem",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ImageFile",
                table: "LostItem",
                type: "nvarchar(150)",
                maxLength: 150,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Description",
                table: "LostItem");

            migrationBuilder.DropColumn(
                name: "ImageFile",
                table: "LostItem");
        }
    }
}
