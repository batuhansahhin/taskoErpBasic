using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Tasko.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class StockCategoryB2CStorefrontMeta : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "B2CMenuOrder",
                table: "ProductCategory",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "CollectionBadge",
                table: "ProductCategory",
                type: "nvarchar(40)",
                maxLength: 40,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsVisibleOnB2C",
                table: "ProductCategory",
                type: "bit",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "B2CMenuOrder",
                table: "ProductCategory");

            migrationBuilder.DropColumn(
                name: "CollectionBadge",
                table: "ProductCategory");

            migrationBuilder.DropColumn(
                name: "IsVisibleOnB2C",
                table: "ProductCategory");
        }
    }
}
