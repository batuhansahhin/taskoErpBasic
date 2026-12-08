using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Tasko.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class B2CStorefrontAdmin : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IsFeaturedOnB2C",
                table: "Product",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "PaymentMethod",
                table: "MarketplaceOrder",
                type: "nvarchar(32)",
                maxLength: 32,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "TransferReceived",
                table: "MarketplaceOrder",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "AnnouncementText",
                table: "Companies",
                type: "nvarchar(240)",
                maxLength: 240,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "HeroBannerText",
                table: "Companies",
                type: "nvarchar(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "HideOutOfStockProducts",
                table: "Companies",
                type: "bit",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<bool>(
                name: "HideUncategorizedProducts",
                table: "Companies",
                type: "bit",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<int>(
                name: "SafetyStockBuffer",
                table: "Companies",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "StorefrontTitle",
                table: "Companies",
                type: "nvarchar(120)",
                maxLength: 120,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "IsFeaturedOnB2C",
                table: "Product");

            migrationBuilder.DropColumn(
                name: "PaymentMethod",
                table: "MarketplaceOrder");

            migrationBuilder.DropColumn(
                name: "TransferReceived",
                table: "MarketplaceOrder");

            migrationBuilder.DropColumn(
                name: "AnnouncementText",
                table: "Companies");

            migrationBuilder.DropColumn(
                name: "HeroBannerText",
                table: "Companies");

            migrationBuilder.DropColumn(
                name: "HideOutOfStockProducts",
                table: "Companies");

            migrationBuilder.DropColumn(
                name: "HideUncategorizedProducts",
                table: "Companies");

            migrationBuilder.DropColumn(
                name: "SafetyStockBuffer",
                table: "Companies");

            migrationBuilder.DropColumn(
                name: "StorefrontTitle",
                table: "Companies");
        }
    }
}
