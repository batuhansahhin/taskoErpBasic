using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Tasko.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class RemoveB2BDealerPortal : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Customers_DealerLoginCode",
                table: "Customers");

            migrationBuilder.DropColumn(
                name: "B2BMinOrderQuantity",
                table: "Product");

            migrationBuilder.DropColumn(
                name: "B2BWholesalePrice",
                table: "Product");

            migrationBuilder.DropColumn(
                name: "IsPublishedOnB2B",
                table: "Product");

            migrationBuilder.DropColumn(
                name: "DealerLoginCode",
                table: "Customers");

            migrationBuilder.DropColumn(
                name: "DealerPasswordHash",
                table: "Customers");

            migrationBuilder.DropColumn(
                name: "IsB2BDealer",
                table: "Customers");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "B2BMinOrderQuantity",
                table: "Product",
                type: "int",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.AddColumn<decimal>(
                name: "B2BWholesalePrice",
                table: "Product",
                type: "decimal(18,4)",
                precision: 18,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<bool>(
                name: "IsPublishedOnB2B",
                table: "Product",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "DealerLoginCode",
                table: "Customers",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DealerPasswordHash",
                table: "Customers",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsB2BDealer",
                table: "Customers",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateIndex(
                name: "IX_Customers_DealerLoginCode",
                table: "Customers",
                column: "DealerLoginCode",
                unique: true,
                filter: "[DealerLoginCode] IS NOT NULL");
        }
    }
}
