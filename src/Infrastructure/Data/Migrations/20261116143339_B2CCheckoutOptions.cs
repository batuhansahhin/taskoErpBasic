using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Tasko.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class B2CCheckoutOptions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Phone",
                table: "MarketplaceOrder",
                type: "nvarchar(32)",
                maxLength: 32,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "ShippingFee",
                table: "MarketplaceOrder",
                type: "decimal(18,4)",
                precision: 18,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<string>(
                name: "B2CBankAccountInfo",
                table: "Companies",
                type: "nvarchar(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "B2CFreeShippingThreshold",
                table: "Companies",
                type: "decimal(18,4)",
                precision: 18,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "B2CShippingFee",
                table: "Companies",
                type: "decimal(18,4)",
                precision: 18,
                scale: 4,
                nullable: false,
                defaultValue: 0m);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Phone",
                table: "MarketplaceOrder");

            migrationBuilder.DropColumn(
                name: "ShippingFee",
                table: "MarketplaceOrder");

            migrationBuilder.DropColumn(
                name: "B2CBankAccountInfo",
                table: "Companies");

            migrationBuilder.DropColumn(
                name: "B2CFreeShippingThreshold",
                table: "Companies");

            migrationBuilder.DropColumn(
                name: "B2CShippingFee",
                table: "Companies");
        }
    }
}
